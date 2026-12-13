using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.Infrastructure.Repositories.Firestore;

public sealed class FirestoreCloudIncidentEventRepository : ICloudIncidentEventRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreCloudIncidentEventRepository(IFirestoreStore store) => _store = store;

    public async Task<IReadOnlyList<CloudIncidentEvent>> GetByIncidentIdAsync(Guid incidentId, CancellationToken cancellationToken = default)
        => (await _store.QueryAsync<CloudIncidentEvent>(
                FirestoreCollections.CloudIncidentEvents,
                e => e.CloudIncidentId == incidentId,
                cancellationToken))
            .OrderBy(e => e.OccurredAt)
            .ToList();

    public Task AddAsync(CloudIncidentEvent evt, CancellationToken cancellationToken = default)
    {
        if (evt.Id == Guid.Empty) evt.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.CloudIncidentEvents, evt.Id.ToString(), evt, cancellationToken);
    }
}

public sealed class FirestoreCloudIncidentGroupRepository : ICloudIncidentGroupRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreCloudIncidentGroupRepository(IFirestoreStore store) => _store = store;

    public async Task<IReadOnlyList<CloudIncidentGroup>> GetActiveGroupsAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var groups = (await _store.QueryAsync<CloudIncidentGroup>(
                FirestoreCollections.CloudIncidentGroups,
                g => g.TenantId == tenantId,
                cancellationToken))
            .OrderByDescending(g => g.DetectedAt)
            .ToList();

        if (groups.Count == 0)
        {
            return groups;
        }

        var groupIds = groups.Select(g => g.Id).ToHashSet();
        var correlations = await _store.QueryAsync<CloudIncidentCorrelation>(
            FirestoreCollections.CloudIncidentCorrelations,
            c => groupIds.Contains(c.GroupId),
            cancellationToken);

        var correlationsByGroup = correlations
            .GroupBy(c => c.GroupId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var group in groups)
        {
            group.Correlations = correlationsByGroup.TryGetValue(group.Id, out var list)
                ? list
                : new List<CloudIncidentCorrelation>();
        }

        return groups;
    }

    public Task<CloudIncidentGroup?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _store.GetByIdAsync<CloudIncidentGroup>(FirestoreCollections.CloudIncidentGroups, id.ToString(), cancellationToken);

    public Task AddAsync(CloudIncidentGroup group, CancellationToken cancellationToken = default)
    {
        if (group.Id == Guid.Empty) group.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.CloudIncidentGroups, group.Id.ToString(), group, cancellationToken);
    }

    public Task UpdateAsync(CloudIncidentGroup group, CancellationToken cancellationToken = default)
        => _store.UpsertAsync(FirestoreCollections.CloudIncidentGroups, group.Id.ToString(), group, cancellationToken);
}

public sealed class FirestoreCloudIncidentImpactRepository : ICloudIncidentImpactRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreCloudIncidentImpactRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<CloudIncidentImpact>> GetByIncidentIdAsync(Guid incidentId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<CloudIncidentImpact>(
            FirestoreCollections.CloudIncidentImpacts,
            i => i.CloudIncidentId == incidentId,
            cancellationToken);

    public Task<IReadOnlyList<CloudIncidentImpact>> GetActiveByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<CloudIncidentImpact>(
            FirestoreCollections.CloudIncidentImpacts,
            i => i.TenantId == tenantId,
            cancellationToken);

    public Task AddAsync(CloudIncidentImpact impact, CancellationToken cancellationToken = default)
    {
        if (impact.Id == Guid.Empty) impact.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.CloudIncidentImpacts, impact.Id.ToString(), impact, cancellationToken);
    }
}

public sealed class FirestoreCloudAlertSubscriptionRepository : ICloudAlertSubscriptionRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreCloudAlertSubscriptionRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<CloudAlertSubscription>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<CloudAlertSubscription>(
            FirestoreCollections.CloudAlertSubscriptions,
            s => s.TenantId == tenantId && !s.IsDeleted,
            cancellationToken);

    public Task<IReadOnlyList<CloudAlertSubscription>> GetByTenantAndUserAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<CloudAlertSubscription>(
            FirestoreCollections.CloudAlertSubscriptions,
            s => s.TenantId == tenantId && s.UserId == userId && !s.IsDeleted,
            cancellationToken);

    public async Task<CloudAlertSubscription?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<CloudAlertSubscription>(FirestoreCollections.CloudAlertSubscriptions, id.ToString(), cancellationToken);
        return item is { IsDeleted: false } ? item : null;
    }

    public Task AddAsync(CloudAlertSubscription subscription, CancellationToken cancellationToken = default)
    {
        if (subscription.Id == Guid.Empty) subscription.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.CloudAlertSubscriptions, subscription.Id.ToString(), subscription, cancellationToken);
    }

    public Task UpdateAsync(CloudAlertSubscription subscription, CancellationToken cancellationToken = default)
        => _store.UpsertAsync(FirestoreCollections.CloudAlertSubscriptions, subscription.Id.ToString(), subscription, cancellationToken);

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<CloudAlertSubscription>(FirestoreCollections.CloudAlertSubscriptions, id.ToString(), cancellationToken);
        if (item is not null)
        {
            item.IsDeleted = true;
            await _store.UpsertAsync(FirestoreCollections.CloudAlertSubscriptions, id.ToString(), item, cancellationToken);
        }
    }
}

public sealed class FirestoreTenantStatusPageSettingsRepository : ITenantStatusPageSettingsRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreTenantStatusPageSettingsRepository(IFirestoreStore store) => _store = store;

    public async Task<TenantStatusPageSettings?> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => (await _store.QueryAsync<TenantStatusPageSettings>(
                FirestoreCollections.TenantStatusPageSettings,
                s => s.TenantId == tenantId && !s.IsDeleted,
                cancellationToken))
            .FirstOrDefault();

    public async Task<TenantStatusPageSettings?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
        => (await _store.QueryAsync<TenantStatusPageSettings>(
                FirestoreCollections.TenantStatusPageSettings,
                s => string.Equals(s.Slug, slug, StringComparison.OrdinalIgnoreCase) && !s.IsDeleted,
                cancellationToken))
            .FirstOrDefault();

    public Task AddAsync(TenantStatusPageSettings settings, CancellationToken cancellationToken = default)
    {
        if (settings.Id == Guid.Empty) settings.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.TenantStatusPageSettings, settings.Id.ToString(), settings, cancellationToken);
    }

    public Task UpdateAsync(TenantStatusPageSettings settings, CancellationToken cancellationToken = default)
        => _store.UpsertAsync(FirestoreCollections.TenantStatusPageSettings, settings.Id.ToString(), settings, cancellationToken);

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<TenantStatusPageSettings>(FirestoreCollections.TenantStatusPageSettings, id.ToString(), cancellationToken);
        if (item is not null)
        {
            item.IsDeleted = true;
            await _store.UpsertAsync(FirestoreCollections.TenantStatusPageSettings, id.ToString(), item, cancellationToken);
        }
    }
}

public sealed class FirestoreServiceDependencyRepository : IServiceDependencyRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreServiceDependencyRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<ServiceDependency>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<ServiceDependency>(
            FirestoreCollections.ServiceDependencies,
            d => d.TenantId == tenantId && !d.IsDeleted,
            cancellationToken);

    public Task<IReadOnlyList<ServiceDependency>> GetBySourceMonitorAsync(Guid monitorId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<ServiceDependency>(
            FirestoreCollections.ServiceDependencies,
            d => d.SourceMonitorId == monitorId && !d.IsDeleted,
            cancellationToken);

    public Task<IReadOnlyList<ServiceDependency>> GetByTargetMonitorAsync(Guid monitorId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<ServiceDependency>(
            FirestoreCollections.ServiceDependencies,
            d => d.TargetMonitorId == monitorId && !d.IsDeleted,
            cancellationToken);

    public Task AddAsync(ServiceDependency dependency, CancellationToken cancellationToken = default)
    {
        if (dependency.Id == Guid.Empty) dependency.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.ServiceDependencies, dependency.Id.ToString(), dependency, cancellationToken);
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<ServiceDependency>(FirestoreCollections.ServiceDependencies, id.ToString(), cancellationToken);
        if (item is not null)
        {
            item.IsDeleted = true;
            await _store.UpsertAsync(FirestoreCollections.ServiceDependencies, id.ToString(), item, cancellationToken);
        }
    }
}

public sealed class FirestoreSlaDefinitionRepository : ISlaDefinitionRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreSlaDefinitionRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<SlaDefinition>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<SlaDefinition>(
            FirestoreCollections.SlaDefinitions,
            s => s.TenantId == tenantId && !s.IsDeleted,
            cancellationToken);

    public async Task<SlaDefinition?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<SlaDefinition>(FirestoreCollections.SlaDefinitions, id.ToString(), cancellationToken);
        return item is { IsDeleted: false } ? item : null;
    }

    public Task AddAsync(SlaDefinition definition, CancellationToken cancellationToken = default)
    {
        if (definition.Id == Guid.Empty) definition.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.SlaDefinitions, definition.Id.ToString(), definition, cancellationToken);
    }

    public Task UpdateAsync(SlaDefinition definition, CancellationToken cancellationToken = default)
        => _store.UpsertAsync(FirestoreCollections.SlaDefinitions, definition.Id.ToString(), definition, cancellationToken);

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<SlaDefinition>(FirestoreCollections.SlaDefinitions, id.ToString(), cancellationToken);
        if (item is not null)
        {
            item.IsDeleted = true;
            await _store.UpsertAsync(FirestoreCollections.SlaDefinitions, id.ToString(), item, cancellationToken);
        }
    }
}

public sealed class FirestoreSlaReportRepository : ISlaReportRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreSlaReportRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<SlaReport>> GetByDefinitionAsync(Guid slaDefinitionId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<SlaReport>(
            FirestoreCollections.SlaReports,
            r => r.SlaDefinitionId == slaDefinitionId,
            cancellationToken);

    public Task<IReadOnlyList<SlaReport>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<SlaReport>(
            FirestoreCollections.SlaReports,
            r => r.TenantId == tenantId,
            cancellationToken);

    public Task AddAsync(SlaReport report, CancellationToken cancellationToken = default)
    {
        if (report.Id == Guid.Empty) report.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.SlaReports, report.Id.ToString(), report, cancellationToken);
    }
}

public sealed class FirestoreAutomationRuleRepository : IAutomationRuleRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreAutomationRuleRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<AutomationRule>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<AutomationRule>(
            FirestoreCollections.AutomationRules,
            r => r.TenantId == tenantId && !r.IsDeleted,
            cancellationToken);

    public async Task<AutomationRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<AutomationRule>(FirestoreCollections.AutomationRules, id.ToString(), cancellationToken);
        return item is { IsDeleted: false } ? item : null;
    }

    public Task AddAsync(AutomationRule rule, CancellationToken cancellationToken = default)
    {
        if (rule.Id == Guid.Empty) rule.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.AutomationRules, rule.Id.ToString(), rule, cancellationToken);
    }

    public Task UpdateAsync(AutomationRule rule, CancellationToken cancellationToken = default)
        => _store.UpsertAsync(FirestoreCollections.AutomationRules, rule.Id.ToString(), rule, cancellationToken);

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<AutomationRule>(FirestoreCollections.AutomationRules, id.ToString(), cancellationToken);
        if (item is not null)
        {
            item.IsDeleted = true;
            await _store.UpsertAsync(FirestoreCollections.AutomationRules, id.ToString(), item, cancellationToken);
        }
    }
}

public sealed class FirestoreNotificationChannelConfigRepository : INotificationChannelConfigRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreNotificationChannelConfigRepository(IFirestoreStore store) => _store = store;

    public Task<IReadOnlyList<NotificationChannelConfig>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<NotificationChannelConfig>(
            FirestoreCollections.NotificationChannelConfigs,
            c => c.TenantId == tenantId && !c.IsDeleted,
            cancellationToken);

    public async Task<NotificationChannelConfig?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<NotificationChannelConfig>(FirestoreCollections.NotificationChannelConfigs, id.ToString(), cancellationToken);
        return item is { IsDeleted: false } ? item : null;
    }

    public Task<IReadOnlyList<NotificationChannelConfig>> GetEnabledByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default)
        => _store.QueryAsync<NotificationChannelConfig>(
            FirestoreCollections.NotificationChannelConfigs,
            c => c.TenantId == tenantId && c.IsEnabled && !c.IsDeleted,
            cancellationToken);

    public Task AddAsync(NotificationChannelConfig config, CancellationToken cancellationToken = default)
    {
        if (config.Id == Guid.Empty) config.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.NotificationChannelConfigs, config.Id.ToString(), config, cancellationToken);
    }

    public Task UpdateAsync(NotificationChannelConfig config, CancellationToken cancellationToken = default)
        => _store.UpsertAsync(FirestoreCollections.NotificationChannelConfigs, config.Id.ToString(), config, cancellationToken);

    public async Task SoftDeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _store.GetByIdAsync<NotificationChannelConfig>(FirestoreCollections.NotificationChannelConfigs, id.ToString(), cancellationToken);
        if (item is not null)
        {
            item.IsDeleted = true;
            await _store.UpsertAsync(FirestoreCollections.NotificationChannelConfigs, id.ToString(), item, cancellationToken);
        }
    }
}

public sealed class FirestoreCloudProviderUptimeSnapshotRepository : ICloudProviderUptimeSnapshotRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreCloudProviderUptimeSnapshotRepository(IFirestoreStore store) => _store = store;

    public async Task<IReadOnlyList<CloudProviderUptimeSnapshot>> GetByProviderAsync(
        Guid providerId,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        var items = await _store.QueryAsync<CloudProviderUptimeSnapshot>(
            FirestoreCollections.CloudProviderUptimeSnapshots,
            s => s.CloudProviderId == providerId
                 && (!from.HasValue || s.Date >= from.Value)
                 && (!to.HasValue || s.Date <= to.Value),
            cancellationToken);

        return items.OrderBy(s => s.Date).ToList();
    }

    public Task AddAsync(CloudProviderUptimeSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        if (snapshot.Id == Guid.Empty) snapshot.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.CloudProviderUptimeSnapshots, snapshot.Id.ToString(), snapshot, cancellationToken);
    }
}

public sealed class FirestoreCloudStatusEventLogRepository : ICloudStatusEventLogRepository
{
    private readonly IFirestoreStore _store;
    public FirestoreCloudStatusEventLogRepository(IFirestoreStore store) => _store = store;

    public async Task<IReadOnlyList<CloudStatusEventLog>> GetByTenantAsync(Guid tenantId, int take = 100, CancellationToken cancellationToken = default)
        => (await _store.QueryAsync<CloudStatusEventLog>(
                FirestoreCollections.CloudStatusEventLogs,
                e => e.TenantId == tenantId,
                cancellationToken))
            .OrderByDescending(e => e.OccurredAt)
            .Take(take)
            .ToList();

    public async Task<IReadOnlyList<CloudStatusEventLog>> GetByTenantAndTypeAsync(
        Guid tenantId,
        CloudStatusEventType eventType,
        int take = 100,
        CancellationToken cancellationToken = default)
        => (await _store.QueryAsync<CloudStatusEventLog>(
                FirestoreCollections.CloudStatusEventLogs,
                e => e.TenantId == tenantId && e.EventType == eventType,
                cancellationToken))
            .OrderByDescending(e => e.OccurredAt)
            .Take(take)
            .ToList();

    public Task AddAsync(CloudStatusEventLog evt, CancellationToken cancellationToken = default)
    {
        if (evt.Id == Guid.Empty) evt.Id = Guid.NewGuid();
        return _store.UpsertAsync(FirestoreCollections.CloudStatusEventLogs, evt.Id.ToString(), evt, cancellationToken);
    }
}
