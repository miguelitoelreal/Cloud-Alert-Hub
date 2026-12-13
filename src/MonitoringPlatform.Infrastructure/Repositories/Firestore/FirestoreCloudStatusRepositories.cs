using System.Text.Json;
using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.Infrastructure.Repositories.Firestore;

public sealed class FirestoreCloudStatusRepository : ICloudStatusRepository
{
    private readonly IFirestoreStore _store;

    public FirestoreCloudStatusRepository(IFirestoreStore store)
    {
        _store = store;
    }

    public async Task<CloudStatusOverviewDto> GetOverviewAsync(CloudStatusQueryDto query)
    {
        var providers = (await _store.GetAllAsync<CloudProvider>(FirestoreCollections.CloudProviders))
            .OrderBy(p => p.Name)
            .ToList();

        var incidents = await _store.GetAllAsync<CloudIncident>(FirestoreCollections.CloudIncidents);
        var providerMap = providers.ToDictionary(p => p.Id);

        var filteredIncidents = incidents.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(query.Provider))
        {
            var slug = query.Provider.Trim();
            filteredIncidents = filteredIncidents.Where(i =>
                providerMap.TryGetValue(i.CloudProviderId, out var p)
                && string.Equals(p.Slug, slug, StringComparison.OrdinalIgnoreCase));
        }

        if (query.Severity.HasValue)
        {
            filteredIncidents = filteredIncidents.Where(i => (int)i.Severity == query.Severity.Value);
        }

        if (query.ActiveOnly)
        {
            filteredIncidents = filteredIncidents.Where(i => i.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            filteredIncidents = filteredIncidents.Where(i =>
                i.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || i.Description.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var take = query.Take > 0 ? query.Take : 100;
        var incidentDtos = filteredIncidents
            .OrderByDescending(i => i.LastUpdatedAt)
            .Take(take)
            .Select(i =>
            {
                providerMap.TryGetValue(i.CloudProviderId, out var p);
                var services = ParseAffectedServices(i.AffectedServicesJson);
                return new CloudIncidentDto
                {
                    Id = i.Id,
                    ProviderId = i.CloudProviderId,
                    ProviderName = p?.Name ?? string.Empty,
                    ProviderSlug = p?.Slug ?? string.Empty,
                    ProviderLogoUrl = p?.LogoUrl ?? string.Empty,
                    Title = i.Title,
                    Description = i.Description,
                    Severity = i.Severity,
                    Status = i.Status,
                    Region = i.Region,
                    AffectedServices = services,
                    Source = i.Source,
                    OfficialUrl = i.OfficialUrl,
                    IsActive = i.IsActive,
                    OccurredAt = i.OccurredAt,
                    LastUpdatedAt = i.LastUpdatedAt,
                    ResolvedAt = i.ResolvedAt,
                    DisplayStatus = i.IsActive ? i.Status.ToString() : "Resolved",
                };
            })
            .ToList();

        var activeByProvider = incidents
            .Where(i => i.IsActive)
            .GroupBy(i => i.CloudProviderId)
            .ToDictionary(g => g.Key, g => g.Count());

        var providerDtos = providers.Select(p => new CloudProviderDto
        {
            Id = p.Id,
            Name = p.Name,
            Slug = p.Slug,
            LogoUrl = p.LogoUrl,
            SourceType = p.SourceType,
            StatusPageUrl = p.StatusPageUrl,
            IsEnabled = p.IsEnabled,
            LastSyncedAt = p.LastSyncedAt,
            LastSyncError = p.LastSyncError,
            ActiveIncidents = activeByProvider.GetValueOrDefault(p.Id, 0),
        }).ToList();

        var activeIncidentsCount = incidents.Count(i => i.IsActive);
        var criticalCount = incidents.Count(i => i.IsActive && i.Severity == CloudIncidentSeverity.Critical);
        var operationalProviders = providerDtos.Count(p => p.IsEnabled && p.ActiveIncidents == 0);

        return new CloudStatusOverviewDto
        {
            Summary = new CloudStatusSummaryDto
            {
                TotalProviders = providerDtos.Count,
                ActiveIncidents = activeIncidentsCount,
                CriticalOutages = criticalCount,
                OperationalServices = operationalProviders,
                LastUpdatedAt = providers.Max(p => p.LastSyncedAt),
            },
            Providers = providerDtos,
            Incidents = incidentDtos,
        };
    }

    public async Task<List<CloudProviderTrendDto>> GetProviderTrendsAsync(DateTime startDate, CancellationToken cancellationToken = default)
    {
        var providers = await _store.GetAllAsync<CloudProvider>(FirestoreCollections.CloudProviders, cancellationToken);
        var incidents = await _store.QueryAsync<CloudIncident>(
            FirestoreCollections.CloudIncidents,
            i => i.OccurredAt >= startDate,
            cancellationToken);

        var byProvider = incidents.GroupBy(i => i.CloudProviderId).ToDictionary(g => g.Key, g => g.ToList());

        return providers.Select(p =>
        {
            byProvider.TryGetValue(p.Id, out var list);
            list ??= new List<CloudIncident>();
            var points = list
                .GroupBy(i => i.OccurredAt.Date)
                .OrderBy(g => g.Key)
                .Select(g => new CloudProviderTrendPointDto
                {
                    Date = g.Key,
                    TotalCount = g.Count(),
                    ActiveCount = g.Count(i => i.IsActive),
                })
                .ToList();

            return new CloudProviderTrendDto
            {
                ProviderSlug = p.Slug,
                ProviderName = p.Name,
                Points = points,
            };
        }).ToList();
    }

    private static IReadOnlyList<string> ParseAffectedServices(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<string>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}

public sealed class FirestoreCloudStatusIngestionRepository : ICloudStatusIngestionRepository
{
    private readonly IFirestoreStore _store;

    public FirestoreCloudStatusIngestionRepository(IFirestoreStore store)
    {
        _store = store;
    }

    public async Task SyncProvidersAsync(IReadOnlyCollection<CloudProviderSeedDto> providers, CancellationToken cancellationToken)
    {
        const string systemTenantSlug = "system-cloud-status";
        var tenants = await _store.GetAllAsync<Tenant>(FirestoreCollections.Tenants, cancellationToken);
        var systemTenant = tenants.FirstOrDefault(t => t.Slug == systemTenantSlug);
        if (systemTenant is null)
        {
            systemTenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = "System Cloud Status",
                Slug = systemTenantSlug,
                CreatedAtUtc = DateTime.UtcNow,
            };
            await _store.UpsertAsync(FirestoreCollections.Tenants, systemTenant.Id.ToString(), systemTenant, cancellationToken);
        }

        var existingProviders = await _store.QueryAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            p => p.TenantId == systemTenant.Id,
            cancellationToken);

        var now = DateTime.UtcNow;
        var configuredSlugs = providers.Select(p => p.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in providers)
        {
            var existing = existingProviders.FirstOrDefault(p =>
                string.Equals(p.Slug, seed.Slug, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                existing.Name = seed.Name;
                existing.LogoUrl = seed.LogoUrl;
                existing.SourceType = seed.SourceType;
                existing.SourceUrl = seed.SourceUrl;
                existing.StatusPageUrl = seed.StatusPageUrl;
                existing.MetadataJson = seed.MetadataJson;
                existing.IsEnabled = seed.IsEnabled;
                existing.UpdatedAt = now;
                await _store.UpsertAsync(FirestoreCollections.CloudProviders, existing.Id.ToString(), existing, cancellationToken);
            }
            else
            {
                var created = new CloudProvider
                {
                    Id = Guid.NewGuid(),
                    TenantId = systemTenant.Id,
                    Name = seed.Name,
                    Slug = seed.Slug,
                    LogoUrl = seed.LogoUrl,
                    SourceType = seed.SourceType,
                    SourceUrl = seed.SourceUrl,
                    StatusPageUrl = seed.StatusPageUrl,
                    MetadataJson = seed.MetadataJson,
                    IsEnabled = seed.IsEnabled,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                await _store.UpsertAsync(FirestoreCollections.CloudProviders, created.Id.ToString(), created, cancellationToken);
            }
        }

        foreach (var existing in existingProviders)
        {
            if (!configuredSlugs.Contains(existing.Slug))
            {
                await _store.DeleteAsync(FirestoreCollections.CloudProviders, existing.Id.ToString(), cancellationToken);
            }
        }
    }

    public async Task<IReadOnlyList<CloudProviderIngestionTargetDto>> GetEnabledProvidersAsync(CancellationToken cancellationToken)
    {
        var providers = await _store.QueryAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            p => p.IsEnabled,
            cancellationToken);

        return providers.Select(p => new CloudProviderIngestionTargetDto
        {
            Id = p.Id,
            TenantId = p.TenantId,
            Name = p.Name,
            Slug = p.Slug,
            LogoUrl = p.LogoUrl,
            SourceType = p.SourceType,
            SourceUrl = p.SourceUrl,
            StatusPageUrl = p.StatusPageUrl,
            MetadataJson = p.MetadataJson,
            IsEnabled = p.IsEnabled,
        }).ToList();
    }

    public async Task<CloudStatusProviderIngestionResultDto> UpsertIncidentsAsync(
        CloudProviderIngestionTargetDto provider,
        IReadOnlyCollection<CloudIncidentIngestionDto> incidents,
        DateTime syncedAtUtc,
        CancellationToken cancellationToken)
    {
        var existingIncidents = await _store.QueryAsync<CloudIncident>(
            FirestoreCollections.CloudIncidents,
            i => i.CloudProviderId == provider.Id,
            cancellationToken);

        var byExternalId = existingIncidents.ToDictionary(i => i.ExternalId, StringComparer.OrdinalIgnoreCase);
        var toUpsert = new List<(string Id, CloudIncident Entity)>();
        var insertedIds = new List<Guid>();
        var updatedIds = new List<Guid>();

        foreach (var dto in incidents)
        {
            var isActive = dto.Status != CloudIncidentStatus.Resolved && dto.ResolvedAt is null;
            var servicesJson = JsonSerializer.Serialize(dto.AffectedServices ?? Array.Empty<string>());

            if (byExternalId.TryGetValue(dto.ExternalId, out var existing))
            {
                existing.Title = dto.Title;
                existing.Description = dto.Description;
                existing.Severity = dto.Severity;
                existing.Status = dto.Status;
                existing.Region = dto.Region;
                existing.AffectedServicesJson = servicesJson;
                existing.Source = dto.Source;
                existing.OfficialUrl = dto.OfficialUrl;
                existing.IsActive = isActive;
                existing.OccurredAt = dto.OccurredAt;
                existing.LastUpdatedAt = dto.LastUpdatedAt;
                existing.ResolvedAt = dto.ResolvedAt;
                existing.UpdatedAt = syncedAtUtc;
                toUpsert.Add((existing.Id.ToString(), existing));
                updatedIds.Add(existing.Id);
            }
            else
            {
                var created = new CloudIncident
                {
                    Id = Guid.NewGuid(),
                    CloudProviderId = provider.Id,
                    ExternalId = dto.ExternalId,
                    Title = dto.Title,
                    Description = dto.Description,
                    Severity = dto.Severity,
                    Status = dto.Status,
                    Region = dto.Region,
                    AffectedServicesJson = servicesJson,
                    Source = dto.Source,
                    OfficialUrl = dto.OfficialUrl,
                    IsActive = isActive,
                    OccurredAt = dto.OccurredAt,
                    LastUpdatedAt = dto.LastUpdatedAt,
                    ResolvedAt = dto.ResolvedAt,
                    CreatedAt = syncedAtUtc,
                    UpdatedAt = syncedAtUtc,
                };
                toUpsert.Add((created.Id.ToString(), created));
                insertedIds.Add(created.Id);
            }
        }

        await _store.UpsertBatchAsync(FirestoreCollections.CloudIncidents, toUpsert, cancellationToken);

        var providerEntity = await _store.GetByIdAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            provider.Id.ToString(),
            cancellationToken);
        if (providerEntity is not null)
        {
            providerEntity.LastSyncedAt = syncedAtUtc;
            providerEntity.LastSyncError = null;
            providerEntity.UpdatedAt = syncedAtUtc;
            await _store.UpsertAsync(FirestoreCollections.CloudProviders, providerEntity.Id.ToString(), providerEntity, cancellationToken);
        }

        return new CloudStatusProviderIngestionResultDto
        {
            ProviderName = provider.Name,
            ProviderSlug = provider.Slug,
            Success = true,
            FetchedIncidents = incidents.Count,
            InsertedIncidents = insertedIds.Count,
            UpdatedIncidents = updatedIds.Count,
            InsertedIds = insertedIds,
            UpdatedIds = updatedIds,
        };
    }

    public async Task<CloudStatusProviderIngestionResultDto> MarkSyncFailureAsync(
        CloudProviderIngestionTargetDto provider,
        DateTime syncedAtUtc,
        string error,
        CancellationToken cancellationToken)
    {
        var providerEntity = await _store.GetByIdAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            provider.Id.ToString(),
            cancellationToken);
        if (providerEntity is not null)
        {
            providerEntity.LastSyncedAt = syncedAtUtc;
            providerEntity.LastSyncError = error;
            providerEntity.UpdatedAt = syncedAtUtc;
            await _store.UpsertAsync(FirestoreCollections.CloudProviders, providerEntity.Id.ToString(), providerEntity, cancellationToken);
        }

        return new CloudStatusProviderIngestionResultDto
        {
            ProviderName = provider.Name,
            ProviderSlug = provider.Slug,
            Success = false,
            Error = error,
        };
    }
}
