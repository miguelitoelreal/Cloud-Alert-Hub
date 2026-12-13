using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.Infrastructure.Repositories.Firestore;

public sealed class FirestoreAlertRuleRepository : IAlertRuleRepository
{
    private readonly IFirestoreStore _store;

    public FirestoreAlertRuleRepository(IFirestoreStore store)
    {
        _store = store;
    }

    public async Task<AlertRuleResponseDto?> GetByIdAsync(Guid id)
    {
        var rule = await _store.GetByIdAsync<AlertRule>(FirestoreCollections.AlertRules, id.ToString());
        return rule is null ? null : ToDto(rule);
    }

    public async Task<IEnumerable<AlertRuleResponseDto>> GetAllByTenantAsync(Guid tenantId)
    {
        var rules = await _store.QueryAsync<AlertRule>(FirestoreCollections.AlertRules, r => r.TenantId == tenantId);
        return rules.OrderByDescending(r => r.CreatedAt).Select(ToDto).ToList();
    }

    public async Task<IEnumerable<AlertRuleResponseDto>> GetEnabledByTenantAndTypeAsync(Guid tenantId, AlertType alertType)
    {
        var rules = await _store.QueryAsync<AlertRule>(
            FirestoreCollections.AlertRules,
            r => r.TenantId == tenantId && r.IsEnabled && r.AlertType == alertType);
        return rules.Select(ToDto).ToList();
    }

    public async Task<IEnumerable<AlertRuleResponseDto>> GetAllEnabledByTypeAsync(AlertType alertType)
    {
        var rules = await _store.QueryAsync<AlertRule>(
            FirestoreCollections.AlertRules,
            r => r.IsEnabled && r.AlertType == alertType);
        return rules.Select(ToDto).ToList();
    }

    public async Task<AlertRuleResponseDto> CreateAsync(Guid tenantId, CreateAlertRuleDto dto)
    {
        var now = DateTime.UtcNow;
        var rule = new AlertRule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = dto.Name,
            AlertType = dto.AlertType,
            Channel = dto.Channel,
            IsEnabled = true,
            ThrottleMinutes = dto.ThrottleMinutes,
            CreatedAt = now,
            UpdatedAt = now,
        };
        rule.SetRecipientEmails(dto.RecipientEmails ?? new());
        rule.SetSelectedProviderIds(dto.SelectedCloudProviderIds ?? new());

        await _store.UpsertAsync(FirestoreCollections.AlertRules, rule.Id.ToString(), rule);
        return ToDto(rule);
    }

    public async Task<AlertRuleResponseDto?> UpdateAsync(Guid id, UpdateAlertRuleDto dto)
    {
        var rule = await _store.GetByIdAsync<AlertRule>(FirestoreCollections.AlertRules, id.ToString());
        if (rule is null)
        {
            return null;
        }

        rule.Name = dto.Name;
        rule.AlertType = dto.AlertType;
        rule.Channel = dto.Channel;
        rule.IsEnabled = dto.IsEnabled;
        rule.ThrottleMinutes = dto.ThrottleMinutes;
        rule.SetRecipientEmails(dto.RecipientEmails ?? new());
        rule.SetSelectedProviderIds(dto.SelectedCloudProviderIds ?? new());
        rule.UpdatedAt = DateTime.UtcNow;

        await _store.UpsertAsync(FirestoreCollections.AlertRules, rule.Id.ToString(), rule);
        return ToDto(rule);
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var rule = await _store.GetByIdAsync<AlertRule>(FirestoreCollections.AlertRules, id.ToString());
        if (rule is null)
        {
            return false;
        }

        await _store.DeleteAsync(FirestoreCollections.AlertRules, id.ToString());
        return true;
    }

    private static AlertRuleResponseDto ToDto(AlertRule r) => new()
    {
        Id = r.Id,
        TenantId = r.TenantId,
        Name = r.Name,
        AlertType = r.AlertType,
        AlertTypeLabel = r.AlertType.ToString(),
        Channel = r.Channel,
        ChannelLabel = r.Channel.ToString(),
        IsEnabled = r.IsEnabled,
        ThrottleMinutes = r.ThrottleMinutes,
        RecipientEmails = r.GetRecipientEmails(),
        SelectedCloudProviderIds = r.GetSelectedProviderIds(),
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt,
    };
}

public sealed class FirestoreAlertHistoryRepository : IAlertHistoryRepository
{
    private readonly IFirestoreStore _store;

    public FirestoreAlertHistoryRepository(IFirestoreStore store)
    {
        _store = store;
    }

    public async Task<IEnumerable<AlertHistoryResponseDto>> GetByTenantAsync(Guid tenantId, int limit = 50)
    {
        var items = await _store.QueryAsync<AlertHistory>(FirestoreCollections.AlertHistories, h => h.TenantId == tenantId);
        return items.OrderByDescending(h => h.SentAt).Take(limit).Select(ToDto).ToList();
    }

    public async Task<IEnumerable<AlertHistoryResponseDto>> GetRecentByTenantAndTypeAsync(Guid tenantId, AlertType alertType, TimeSpan window)
    {
        var cutoff = DateTime.UtcNow - window;
        var items = await _store.QueryAsync<AlertHistory>(
            FirestoreCollections.AlertHistories,
            h => h.TenantId == tenantId && h.AlertType == alertType && h.SentAt >= cutoff);
        return items.OrderByDescending(h => h.SentAt).Select(ToDto).ToList();
    }

    public async Task<IEnumerable<AlertHistoryResponseDto>> GetRecentByTenantAsync(Guid tenantId, TimeSpan window)
    {
        var cutoff = DateTime.UtcNow - window;
        var items = await _store.QueryAsync<AlertHistory>(
            FirestoreCollections.AlertHistories,
            h => h.TenantId == tenantId && h.SentAt >= cutoff);
        return items.OrderByDescending(h => h.SentAt).Select(ToDto).ToList();
    }

    public async Task<bool> WasRecentlySentAsync(string recipientEmail, AlertType alertType, TimeSpan window)
    {
        var cutoff = DateTime.UtcNow - window;
        var items = await _store.QueryAsync<AlertHistory>(
            FirestoreCollections.AlertHistories,
            h => string.Equals(h.RecipientEmail, recipientEmail, StringComparison.OrdinalIgnoreCase)
                 && h.AlertType == alertType
                 && h.SentAt >= cutoff
                 && h.IsSuccess);
        return items.Count > 0;
    }

    public async Task RecordAsync(AlertHistory history)
    {
        if (history.Id == Guid.Empty)
        {
            history.Id = Guid.NewGuid();
        }
        await _store.UpsertAsync(FirestoreCollections.AlertHistories, history.Id.ToString(), history);
    }

    private static AlertHistoryResponseDto ToDto(AlertHistory h) => new()
    {
        Id = h.Id,
        TenantId = h.TenantId,
        AlertRuleId = h.AlertRuleId,
        AlertType = h.AlertType,
        AlertTypeLabel = h.AlertType.ToString(),
        Channel = h.Channel,
        Subject = h.Subject,
        RecipientEmail = h.RecipientEmail,
        SentAt = h.SentAt,
        IsSuccess = h.IsSuccess,
        ErrorMessage = h.ErrorMessage,
    };
}
