using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using DomainMonitor = MonitoringPlatform.Domain.Entities.Monitor;

namespace MonitoringPlatform.Infrastructure.Repositories.Firestore;

public sealed class FirestoreMonitorRepository : IMonitorRepository
{
    private readonly IFirestoreStore _store;
    private readonly ICurrentUserContext _currentUser;

    public FirestoreMonitorRepository(IFirestoreStore store, ICurrentUserContext currentUser)
    {
        _store = store;
        _currentUser = currentUser;
    }

    public async Task<MonitorResponseDto?> GetByIdAsync(Guid id)
    {
        var monitor = await _store.GetByIdAsync<DomainMonitor>(FirestoreCollections.Monitors, id.ToString());
        if (monitor is null || (_currentUser.TenantId != Guid.Empty && monitor.TenantId != _currentUser.TenantId))
        {
            return null;
        }

        return ToDto(monitor);
    }

    public async Task<IEnumerable<MonitorResponseDto>> GetAllAsync()
    {
        var monitors = await _store.GetAllAsync<DomainMonitor>(FirestoreCollections.Monitors);
        if (_currentUser.TenantId != Guid.Empty)
        {
            monitors = monitors.Where(m => m.TenantId == _currentUser.TenantId).ToList();
        }

        return monitors.OrderByDescending(m => m.CreatedAt).Select(ToDto).ToList();
    }

    public async Task<MonitorResponseDto> CreateAsync(CreateMonitorDto dto)
    {
        var now = DateTime.UtcNow;
        var monitor = new DomainMonitor
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId != Guid.Empty ? _currentUser.TenantId : Guid.NewGuid(),
            Name = dto.Name,
            Url = dto.Url,
            IntervalInSeconds = dto.IntervalInSeconds,
            Status = MonitorStatus.Unknown,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await _store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor);
        return ToDto(monitor);
    }

    public async Task<MonitorResponseDto?> UpdateAsync(Guid id, UpdateMonitorDto dto)
    {
        var monitor = await _store.GetByIdAsync<DomainMonitor>(FirestoreCollections.Monitors, id.ToString());
        if (monitor is null || (_currentUser.TenantId != Guid.Empty && monitor.TenantId != _currentUser.TenantId))
        {
            return null;
        }

        monitor.Name = dto.Name;
        monitor.Url = dto.Url;
        monitor.IntervalInSeconds = dto.IntervalInSeconds;
        monitor.UpdatedAt = DateTime.UtcNow;

        await _store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor);
        return ToDto(monitor);
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var monitor = await _store.GetByIdAsync<DomainMonitor>(FirestoreCollections.Monitors, id.ToString());
        if (monitor is null || (_currentUser.TenantId != Guid.Empty && monitor.TenantId != _currentUser.TenantId))
        {
            return false;
        }

        await _store.DeleteAsync(FirestoreCollections.Monitors, id.ToString());
        return true;
    }

    private static MonitorResponseDto ToDto(DomainMonitor m) => new()
    {
        Id = m.Id,
        Name = m.Name,
        Url = m.Url,
        IntervalInSeconds = m.IntervalInSeconds,
        Status = (int)m.Status,
        CreatedAt = m.CreatedAt,
        UpdatedAt = m.UpdatedAt,
    };
}

public sealed class FirestoreMonitorLogRepository : IMonitorLogRepository
{
    private readonly IFirestoreStore _store;

    public FirestoreMonitorLogRepository(IFirestoreStore store)
    {
        _store = store;
    }

    public async Task<IReadOnlyList<MonitorLogResponseDto>> GetByMonitorIdAsync(Guid monitorId, int take = 100)
    {
        var logs = await _store.QueryAsync<MonitorLog>(
            FirestoreCollections.MonitorLogs,
            l => l.MonitorId == monitorId);

        return logs
            .OrderByDescending(l => l.CheckedAt)
            .Take(take)
            .Select(l => new MonitorLogResponseDto
            {
                Id = l.Id,
                MonitorId = l.MonitorId,
                Status = (int)l.Status,
                StatusCode = l.StatusCode,
                ResponseTimeMs = l.ResponseTimeMs,
                DnsTimeMs = l.DnsTimeMs,
                ConnectTimeMs = l.ConnectTimeMs,
                TlsTimeMs = l.TlsTimeMs,
                TtfbTimeMs = l.TtfbTimeMs,
                CheckedAt = l.CheckedAt,
                ErrorMessage = l.ErrorMessage,
            })
            .ToList();
    }
}

public sealed class FirestoreMonitorExecutionRepository : IMonitorExecutionRepository
{
    private readonly IFirestoreStore _store;

    public FirestoreMonitorExecutionRepository(IFirestoreStore store)
    {
        _store = store;
    }

    public async Task<IReadOnlyList<DueMonitorDto>> GetDueMonitorsAsync(
        DateTime nowUtc,
        IReadOnlyCollection<Guid> excludedMonitorIds,
        CancellationToken cancellationToken)
    {
        var monitors = await _store.GetAllAsync<DomainMonitor>(FirestoreCollections.Monitors, cancellationToken);
        var logs = await _store.GetAllAsync<MonitorLog>(FirestoreCollections.MonitorLogs, cancellationToken);
        var excluded = excludedMonitorIds.ToHashSet();

        var latestByMonitor = logs
            .GroupBy(l => l.MonitorId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.CheckedAt));

        var due = new List<DueMonitorDto>();
        foreach (var m in monitors)
        {
            if (excluded.Contains(m.Id))
            {
                continue;
            }

            if (!latestByMonitor.TryGetValue(m.Id, out var lastChecked)
                || lastChecked.AddSeconds(m.IntervalInSeconds) <= nowUtc)
            {
                due.Add(new DueMonitorDto
                {
                    Id = m.Id,
                    TenantId = m.TenantId,
                    Name = m.Name,
                    Url = m.Url,
                    IntervalInSeconds = m.IntervalInSeconds,
                });
            }
        }

        return due;
    }

    public async Task<RecordedMonitorCheckDto> RecordCheckResultAsync(
        RecordMonitorCheckDto dto,
        CancellationToken cancellationToken)
    {
        var monitor = await _store.GetByIdAsync<DomainMonitor>(
            FirestoreCollections.Monitors,
            dto.MonitorId.ToString(),
            cancellationToken)
            ?? throw new InvalidOperationException($"Monitor {dto.MonitorId} was not found.");

        monitor.Status = (MonitorStatus)dto.Status;
        monitor.UpdatedAt = dto.CheckedAt;
        await _store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor, cancellationToken);

        var log = new MonitorLog
        {
            Id = Guid.NewGuid(),
            MonitorId = monitor.Id,
            Status = (MonitorStatus)dto.Status,
            StatusCode = dto.StatusCode,
            ResponseTimeMs = dto.ResponseTimeMs,
            DnsTimeMs = dto.DnsTimeMs,
            ConnectTimeMs = dto.ConnectTimeMs,
            TlsTimeMs = dto.TlsTimeMs,
            TtfbTimeMs = dto.TtfbTimeMs,
            CheckedAt = dto.CheckedAt,
            ErrorMessage = dto.ErrorMessage,
        };
        await _store.UpsertAsync(FirestoreCollections.MonitorLogs, log.Id.ToString(), log, cancellationToken);

        var allLogs = await _store.QueryAsync<MonitorLog>(
            FirestoreCollections.MonitorLogs,
            l => l.MonitorId == monitor.Id,
            cancellationToken);

        var totalChecks = allLogs.Count;
        var failedChecks = allLogs.Count(l => l.Status != MonitorStatus.Online);
        var uptimePct = totalChecks > 0
            ? Math.Round((double)(totalChecks - failedChecks) / totalChecks * 100.0, 2)
            : (double?)null;

        return new RecordedMonitorCheckDto
        {
            Monitor = new DashboardMonitorSummaryDto
            {
                Id = monitor.Id,
                Name = monitor.Name,
                Url = monitor.Url,
                CurrentStatus = (int)monitor.Status,
                LastCheckedAt = log.CheckedAt,
                LastResponseTimeMs = log.ResponseTimeMs,
                LastDnsTimeMs = log.DnsTimeMs,
                LastConnectTimeMs = log.ConnectTimeMs,
                LastTlsTimeMs = log.TlsTimeMs,
                LastTtfbTimeMs = log.TtfbTimeMs,
                UptimePercentage = uptimePct,
                TotalChecks = totalChecks,
                FailedChecks = failedChecks,
            },
            Log = new MonitorLogDto
            {
                Id = log.Id,
                MonitorId = log.MonitorId,
                Status = (int)log.Status,
                StatusCode = log.StatusCode,
                ResponseTimeMs = log.ResponseTimeMs,
                DnsTimeMs = log.DnsTimeMs,
                ConnectTimeMs = log.ConnectTimeMs,
                TlsTimeMs = log.TlsTimeMs,
                TtfbTimeMs = log.TtfbTimeMs,
                CheckedAt = log.CheckedAt,
                ErrorMessage = log.ErrorMessage,
            },
        };
    }
}

public sealed class FirestoreDashboardRepository : IDashboardRepository
{
    private readonly IFirestoreStore _store;
    private readonly ICurrentUserContext _currentUser;

    public FirestoreDashboardRepository(IFirestoreStore store, ICurrentUserContext currentUser)
    {
        _store = store;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<DashboardMonitorSummaryDto>> GetMonitorSummariesAsync()
    {
        var monitors = await _store.GetAllAsync<DomainMonitor>(FirestoreCollections.Monitors);
        if (_currentUser.TenantId != Guid.Empty)
        {
            monitors = monitors.Where(m => m.TenantId == _currentUser.TenantId).ToList();
        }

        var logs = await _store.GetAllAsync<MonitorLog>(FirestoreCollections.MonitorLogs);
        var logsByMonitor = logs.GroupBy(l => l.MonitorId).ToDictionary(g => g.Key, g => g.ToList());

        return monitors.Select(m =>
        {
            logsByMonitor.TryGetValue(m.Id, out var monitorLogs);
            monitorLogs ??= new List<MonitorLog>();
            var latest = monitorLogs.OrderByDescending(l => l.CheckedAt).FirstOrDefault();
            var total = monitorLogs.Count;
            var failed = monitorLogs.Count(l => l.Status != MonitorStatus.Online);

            return new DashboardMonitorSummaryDto
            {
                Id = m.Id,
                Name = m.Name,
                Url = m.Url,
                CurrentStatus = (int)(latest?.Status ?? m.Status),
                LastCheckedAt = latest?.CheckedAt,
                LastResponseTimeMs = latest?.ResponseTimeMs,
                LastDnsTimeMs = latest?.DnsTimeMs,
                LastConnectTimeMs = latest?.ConnectTimeMs,
                LastTlsTimeMs = latest?.TlsTimeMs,
                LastTtfbTimeMs = latest?.TtfbTimeMs,
                UptimePercentage = total > 0 ? Math.Round((double)(total - failed) / total * 100.0, 2) : null,
                TotalChecks = total,
                FailedChecks = failed,
            };
        }).ToList();
    }
}
