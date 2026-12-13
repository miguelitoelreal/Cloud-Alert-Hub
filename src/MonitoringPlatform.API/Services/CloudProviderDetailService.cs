using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.CloudStatus;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Services
{
    public class CloudProviderDetailService : ICloudProviderDetailService
    {
        private readonly IFirestoreStore _store;

        public CloudProviderDetailService(IFirestoreStore store)
        {
            _store = store;
        }

        public async Task<CloudProviderDetailDto?> GetProviderDetailAsync(
            Guid tenantId,
            string providerSlug,
            CancellationToken cancellationToken = default)
        {
            var provider = (await _store.QueryAsync<CloudProvider>(
                FirestoreCollections.CloudProviders,
                x => x.Slug == providerSlug && x.IsEnabled,
                cancellationToken)).FirstOrDefault();

            if (provider is null)
            {
                return null;
            }

            var recentIncidents = (await _store.QueryAsync<CloudIncident>(
                    FirestoreCollections.CloudIncidents,
                    x => x.CloudProviderId == provider.Id,
                    cancellationToken))
                .OrderByDescending(x => x.OccurredAt)
                .Select(x => new CloudIncidentDto
                {
                    Id = x.Id,
                    ProviderId = x.CloudProviderId,
                    ProviderName = provider.Name,
                    ProviderSlug = provider.Slug,
                    ProviderLogoUrl = provider.LogoUrl,
                    Title = x.Title,
                    Description = x.Description,
                    Severity = x.Severity,
                    Status = x.Status,
                    Region = x.Region,
                    AffectedServices = CloudStatusParsingHelpers.DeserializeServices(x.AffectedServicesJson),
                    Source = x.Source,
                    OfficialUrl = x.OfficialUrl,
                    IsActive = x.IsActive,
                    OccurredAt = x.OccurredAt,
                    LastUpdatedAt = x.LastUpdatedAt,
                    ResolvedAt = x.ResolvedAt,
                    DisplayStatus = CloudStatusParsingHelpers.DetermineDisplayStatus(x.Status, x.Severity, x.IsActive),
                })
                .ToList();

            var incidentIds = recentIncidents.Select(i => i.Id).ToHashSet();
            var recentEvents = (await _store.QueryAsync<CloudIncidentEvent>(
                    FirestoreCollections.CloudIncidentEvents,
                    x => incidentIds.Contains(x.CloudIncidentId),
                    cancellationToken))
                .OrderByDescending(x => x.OccurredAt)
                .Take(50)
                .Select(x => new CloudIncidentEventDto
                {
                    Id = x.Id,
                    CloudIncidentId = x.CloudIncidentId,
                    PreviousStatus = x.PreviousStatus,
                    NewStatus = x.NewStatus,
                    PreviousSeverity = x.PreviousSeverity,
                    NewSeverity = x.NewSeverity,
                    EventDescription = x.EventDescription,
                    OccurredAt = x.OccurredAt,
                })
                .ToList();

            var affectedServices = recentIncidents
                .SelectMany(x => x.AffectedServices)
                .Distinct()
                .ToList();

            var affectedRegions = recentIncidents
                .Select(x => x.Region)
                .OfType<string>()
                .Distinct()
                .ToList();

            var snapshot = (await _store.QueryAsync<CloudProviderUptimeSnapshot>(
                    FirestoreCollections.CloudProviderUptimeSnapshots,
                    x => x.CloudProviderId == provider.Id,
                    cancellationToken))
                .OrderByDescending(x => x.Date)
                .FirstOrDefault();

            var analytics = new CloudProviderAnalyticsDto
            {
                ProviderId = provider.Id,
                ProviderName = provider.Name,
                ProviderSlug = provider.Slug,
                UptimePercent = snapshot?.UptimePercent ?? 100m,
                IncidentCount = recentIncidents.Count(),
                AvgMttrMinutes = snapshot?.AvgMttrMinutes ?? 0,
                DowntimeMinutes = snapshot?.DowntimeMinutes ?? 0,
                SeverityDistribution = recentIncidents
                    .GroupBy(x => x.Severity)
                    .Select(g => new CloudIncidentSeverityCountDto
                    {
                        Severity = g.Key,
                        Count = g.Count(),
                    })
                    .ToList(),
                Trends = [],
            };

            return new CloudProviderDetailDto
            {
                Provider = new CloudProviderDto
                {
                    Id = provider.Id,
                    Name = provider.Name,
                    Slug = provider.Slug,
                    LogoUrl = provider.LogoUrl,
                    SourceType = provider.SourceType,
                    StatusPageUrl = provider.StatusPageUrl,
                    IsEnabled = provider.IsEnabled,
                    LastSyncedAt = provider.LastSyncedAt,
                    LastSyncError = provider.LastSyncError,
                    ActiveIncidents = recentIncidents.Count(i => i.IsActive),
                },
                RecentIncidents = recentIncidents,
                RecentEvents = recentEvents,
                Analytics = analytics,
                AffectedRegions = affectedRegions,
                AffectedServices = affectedServices,
            };
        }
    }
}
