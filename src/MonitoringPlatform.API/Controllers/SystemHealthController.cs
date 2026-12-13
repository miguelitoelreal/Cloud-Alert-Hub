using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Controllers
{
    [ApiController]
    [Route("api/system")]
    [Authorize(Roles = "Admin")]
    public class SystemHealthController : ControllerBase
    {
        private readonly IFirestoreStore _store;
        private readonly ICurrentUserContext _currentUser;
        private readonly ILogger<SystemHealthController> _logger;
        private static readonly DateTime _startupAt = DateTime.UtcNow;

        public SystemHealthController(
            IFirestoreStore store,
            ICurrentUserContext currentUser,
            ILogger<SystemHealthController> logger)
        {
            _store = store;
            _currentUser = currentUser;
            _logger = logger;
        }

        [HttpGet("health")]
        public async Task<IActionResult> GetHealth(CancellationToken cancellationToken)
        {
            var snapshots = await _store.GetAllAsync<CloudProviderUptimeSnapshot>(
                FirestoreCollections.CloudProviderUptimeSnapshots,
                cancellationToken);
            var lastIngestion = snapshots
                .OrderByDescending(x => x.Date)
                .Select(x => (DateTime?)x.Date)
                .FirstOrDefault();

            var allProviders = await _store.GetAllAsync<CloudProvider>(
                FirestoreCollections.CloudProviders,
                cancellationToken);

            var failedProviders = allProviders
                .Where(x => x.TenantId == _currentUser.TenantId && x.IsEnabled && x.LastSyncError != null)
                .Select(x => new { x.Name, x.LastSyncError })
                .ToList();

            var monitors = await _store.QueryAsync<Domain.Entities.Monitor>(
                FirestoreCollections.Monitors,
                x => x.TenantId == _currentUser.TenantId,
                cancellationToken);
            var totalMonitors = monitors.Count;

            var systemTenants = await _store.QueryAsync<Tenant>(
                FirestoreCollections.Tenants,
                t => t.Slug == "system-cloud-status",
                cancellationToken);
            var systemTenantId = systemTenants.FirstOrDefault()?.Id ?? Guid.Empty;

            var relevantProviderIds = allProviders
                .Where(p => p.TenantId == _currentUser.TenantId || (p.TenantId == systemTenantId && p.SourceType != CloudStatusSourceType.MicrosoftGraphServiceHealth))
                .Select(p => p.Id)
                .ToHashSet();

            var activeIncidentsList = await _store.QueryAsync<CloudIncident>(
                FirestoreCollections.CloudIncidents,
                x => x.IsActive && relevantProviderIds.Contains(x.CloudProviderId),
                cancellationToken);
            var activeIncidents = activeIncidentsList.Count;

            var cutoff = DateTime.UtcNow.AddDays(-1);
            var recentAlertsList = await _store.QueryAsync<AlertHistory>(
                FirestoreCollections.AlertHistories,
                x => x.TenantId == _currentUser.TenantId && x.SentAt > cutoff,
                cancellationToken);
            var recentAlerts = recentAlertsList.Count;

            var recentSyncEventsList = await _store.QueryAsync<CloudStatusEventLog>(
                FirestoreCollections.CloudStatusEventLogs,
                x => x.TenantId == _currentUser.TenantId && x.EventType == CloudStatusEventType.ProviderSyncFailed && x.OccurredAt > cutoff,
                cancellationToken);
            var recentSyncEvents = recentSyncEventsList
                .OrderByDescending(x => x.OccurredAt)
                .Take(5)
                .Select(x => new { x.PayloadJson, x.OccurredAt })
                .ToList();

            var tenantUsersList = await _store.QueryAsync<FirebaseUserRecord>(
                FirestoreCollections.Users,
                x => x.TenantId == _currentUser.TenantId,
                cancellationToken);
            var tenantUsers = tenantUsersList.Count;

            return Ok(new
            {
                signalRState = "connected",
                lastCloudIngestionAt = lastIngestion,
                failedProviders = failedProviders.Select(x => x.Name).ToList(),
                failedProviderDetails = failedProviders.Select(x => new { x.Name, x.LastSyncError }).ToList(),
                activeWorkers = 2,
                uptimeMinutes = (int)(DateTime.UtcNow - _startupAt).TotalMinutes,
                totalMonitors,
                activeIncidents,
                recentAlerts,
                recentErrors = recentSyncEvents.Select(x => new { Message = x.PayloadJson ?? "Sync failed", Timestamp = x.OccurredAt }).ToList(),
                tenantUsers,
            });
        }
    }
}
