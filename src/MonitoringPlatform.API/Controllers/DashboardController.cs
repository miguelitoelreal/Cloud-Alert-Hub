using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Application.Services;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DashboardController : ControllerBase
    {
        private readonly DashboardService _service;
        private readonly IFirestoreStore _store;
        private readonly ICurrentUserContext _currentUser;

        public DashboardController(DashboardService service, IFirestoreStore store, ICurrentUserContext currentUser)
        {
            _service = service;
            _store = store;
            _currentUser = currentUser;
        }

        [HttpGet("monitors")]
        public async Task<IActionResult> GetMonitors()
        {
            var result = await _service.GetMonitorSummariesAsync();
            return Ok(result);
        }

        [HttpGet("alerts-summary")]
        public async Task<IActionResult> GetAlertsSummary(CancellationToken cancellationToken)
        {
            var offlineMonitorEntities = await _store.QueryAsync<Domain.Entities.Monitor>(
                FirestoreCollections.Monitors,
                m => m.TenantId == _currentUser.TenantId && m.Status == MonitorStatus.Offline,
                cancellationToken);
            var offlineMonitors = offlineMonitorEntities
                .Select(m => new { m.Id, m.Name })
                .ToList();

            var systemTenants = await _store.QueryAsync<Tenant>(
                FirestoreCollections.Tenants,
                t => t.Slug == "system-cloud-status",
                cancellationToken);
            var systemTenantId = systemTenants.FirstOrDefault()?.Id ?? Guid.Empty;

            var relevantProvidersList = await _store.QueryAsync<CloudProvider>(
                FirestoreCollections.CloudProviders,
                p => p.TenantId == _currentUser.TenantId || (p.TenantId == systemTenantId && p.SourceType != CloudStatusSourceType.MicrosoftGraphServiceHealth),
                cancellationToken);
            var relevantProviders = relevantProvidersList.ToDictionary(p => p.Id);

            var activeIncidentsList = await _store.QueryAsync<CloudIncident>(
                FirestoreCollections.CloudIncidents,
                i => i.IsActive && relevantProviders.ContainsKey(i.CloudProviderId),
                cancellationToken);
            var activeCloudIncidents = activeIncidentsList
                .Select(i => new
                {
                    i.Id,
                    i.Title,
                    ProviderName = relevantProviders[i.CloudProviderId].Name,
                    i.Severity,
                    i.OfficialUrl,
                })
                .ToList();

            var activeSlaDefs = await _store.QueryAsync<SlaDefinition>(
                FirestoreCollections.SlaDefinitions,
                d => !d.IsDeleted,
                cancellationToken);
            var activeSlaDefIds = activeSlaDefs.Select(d => d.Id).ToHashSet();

            var slaBreachReports = await _store.QueryAsync<SlaReport>(
                FirestoreCollections.SlaReports,
                r => r.TenantId == _currentUser.TenantId && r.BreachCount > 0 && activeSlaDefIds.Contains(r.SlaDefinitionId),
                cancellationToken);
            var slaBreaches = slaBreachReports.Count;

            Console.WriteLine($"[AlertsSummary] offlineMonitors={offlineMonitors.Count}, activeCloudIncidents={activeCloudIncidents.Count}, slaBreaches={slaBreaches}");

            // Create notifications for active alerts if they don't exist
            var totalAlerts = offlineMonitors.Count + activeCloudIncidents.Count + slaBreaches;
            if (totalAlerts > 0)
            {
                var existingNotifications = await _store.QueryAsync<UserNotification>(
                    FirestoreCollections.UserNotifications,
                    n => n.UserId == _currentUser.UserId && !n.IsRead,
                    cancellationToken);

                if (existingNotifications.Count == 0)
                {
                    // Create a single notification for all alerts
                    var notification = new UserNotification
                    {
                        Id = Guid.NewGuid(),
                        UserId = _currentUser.UserId,
                        TenantId = _currentUser.TenantId,
                        NotificationType = "alerts_summary",
                        ResourceId = null,
                        ResourceTitle = $"{totalAlerts} alerta(s) activa(s)",
                        ResourceUrl = null,
                        IsRead = false,
                        CreatedAtUtc = DateTime.UtcNow,
                    };
                    await _store.UpsertAsync(
                        FirestoreCollections.UserNotifications,
                        notification.Id.ToString(),
                        notification,
                        cancellationToken);
                }
            }

            return Ok(new
            {
                offlineMonitors = offlineMonitors.Select(m => new { id = m.Id, name = m.Name }),
                activeCloudIncidents = activeCloudIncidents.Select(i => new { id = i.Id, title = i.Title, providerName = i.ProviderName, severity = i.Severity, officialUrl = i.OfficialUrl }),
                slaBreaches,
                total = offlineMonitors.Count + activeCloudIncidents.Count + slaBreaches,
            });
        }
    }
}
