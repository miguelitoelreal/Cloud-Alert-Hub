using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using DomainMonitor = MonitoringPlatform.Domain.Entities.Monitor;

namespace MonitoringPlatform.API.Services;

/// <summary>
/// Seeds realistic sample data on startup when DemoMode:Enabled is true so
/// Cloud Alert Hub can be explored immediately without external credentials.
/// </summary>
public static class DemoSeedService
{
    public const string DemoEmail = "demo@cloudalerthub.dev";
    public const string DemoPassword = "Demo1234!";

    public static async Task SeedIfEnabledAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue<bool>("DemoMode:Enabled"))
        {
            return;
        }

        var store = services.GetRequiredService<IFirestoreStore>();
        var existing = await store.QueryAsync<FirebaseUserRecord>(
            FirestoreCollections.Users,
            u => string.Equals(u.Email, DemoEmail, StringComparison.OrdinalIgnoreCase),
            cancellationToken);

        if (existing.Count > 0)
        {
            return;
        }

        var authService = services.GetRequiredService<AuthService>();
        var session = await authService.RegisterAsync(new RegisterRequestDto
        {
            Name = "Demo Workspace",
            Email = DemoEmail,
            Password = DemoPassword,
        }, cancellationToken);

        var tenantId = session.User.TenantId;
        var now = DateTime.UtcNow;

        await SeedMonitorsAsync(store, tenantId, now, cancellationToken);
        await SeedCloudIncidentsAsync(store, services, tenantId, now, cancellationToken);
    }

    private static async Task SeedMonitorsAsync(
        IFirestoreStore store,
        Guid tenantId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var monitors = new[]
        {
            new DomainMonitor
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Payments API",
                Url = "https://httpbin.org/status/200",
                IntervalInSeconds = 60,
                Status = MonitorStatus.Online,
                CreatedAt = now.AddDays(-3),
                UpdatedAt = now.AddMinutes(-2),
            },
            new DomainMonitor
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Auth Gateway",
                Url = "https://httpbin.org/delay/1",
                IntervalInSeconds = 60,
                Status = MonitorStatus.Online,
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddMinutes(-1),
            },
            new DomainMonitor
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Checkout Webhook",
                Url = "https://httpbin.org/status/503",
                IntervalInSeconds = 120,
                Status = MonitorStatus.Offline,
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddMinutes(-3),
            },
        };

        var logs = new List<MonitorLog>();
        foreach (var monitor in monitors)
        {
            await store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor, cancellationToken);

            for (var i = 5; i >= 1; i--)
            {
                var isDown = monitor.Status == MonitorStatus.Offline && i <= 2;
                logs.Add(new MonitorLog
                {
                    Id = Guid.NewGuid(),
                    MonitorId = monitor.Id,
                    Status = isDown ? MonitorStatus.Offline : MonitorStatus.Online,
                    StatusCode = isDown ? 503 : 200,
                    ResponseTimeMs = isDown ? 920 : 110 + i * 18,
                    CheckedAt = now.AddMinutes(-i * 5),
                    ErrorMessage = isDown ? "Upstream 503 Service Unavailable" : null,
                });
            }
        }

        await store.UpsertBatchAsync(
            FirestoreCollections.MonitorLogs,
            logs.Select(l => (l.Id.ToString(), l)),
            cancellationToken);
    }

    private static async Task SeedCloudIncidentsAsync(
        IFirestoreStore store,
        IServiceProvider services,
        Guid tenantId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var providers = (await store.GetAllAsync<CloudProvider>(FirestoreCollections.CloudProviders, cancellationToken)).ToList();
        if (providers.Count == 0)
        {
            var fallbackProvider = new CloudProvider
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "AWS",
                Slug = "aws",
                LogoUrl = "https://cdn.simpleicons.org/amazonaws/FF9900",
                SourceType = CloudStatusSourceType.Rss,
                SourceUrl = "https://status.aws.amazon.com/rss/all.rss",
                StatusPageUrl = "https://health.aws.amazon.com/health/status",
                IsEnabled = true,
                CreatedAt = now.AddDays(-7),
                UpdatedAt = now,
                LastSyncedAt = now,
            };
            await store.UpsertAsync(FirestoreCollections.CloudProviders, fallbackProvider.Id.ToString(), fallbackProvider, cancellationToken);
            providers.Add(fallbackProvider);
        }

        var existingIncidents = await store.GetAllAsync<CloudIncident>(FirestoreCollections.CloudIncidents, cancellationToken);
        if (existingIncidents.Count > 0)
        {
            return;
        }

        var primary = providers[0];
        var secondary = providers.Count > 1 ? providers[1] : primary;

        var incidents = new[]
        {
            new CloudIncident
            {
                Id = Guid.NewGuid(),
                CloudProviderId = primary.Id,
                ExternalId = "demo-incident-1",
                Title = "Elevated API Gateway latency in us-east-1",
                Description = "Investigating increased error rates and elevated latency affecting API Gateway and Lambda.",
                Severity = CloudIncidentSeverity.Major,
                Status = CloudIncidentStatus.Investigating,
                Region = "us-east-1",
                AffectedServicesJson = "[\"API Gateway\",\"Lambda\"]",
                Source = "Demo Seed",
                OfficialUrl = primary.StatusPageUrl ?? string.Empty,
                IsActive = true,
                OccurredAt = now.AddMinutes(-35),
                LastUpdatedAt = now.AddMinutes(-5),
                CreatedAt = now.AddMinutes(-35),
                UpdatedAt = now.AddMinutes(-5),
            },
            new CloudIncident
            {
                Id = Guid.NewGuid(),
                CloudProviderId = secondary.Id,
                ExternalId = "demo-incident-2",
                Title = "Intermittent edge routing delays in us-east-1",
                Description = "Mitigating elevated packet loss across edge POPs affecting API Gateway upstreams.",
                Severity = CloudIncidentSeverity.Minor,
                Status = CloudIncidentStatus.Monitoring,
                Region = "us-east-1",
                AffectedServicesJson = "[\"Edge Network\",\"API Gateway\"]",
                Source = "Demo Seed",
                OfficialUrl = secondary.StatusPageUrl ?? string.Empty,
                IsActive = true,
                OccurredAt = now.AddMinutes(-25),
                LastUpdatedAt = now.AddMinutes(-3),
                CreatedAt = now.AddMinutes(-25),
                UpdatedAt = now.AddMinutes(-3),
            },
        };

        await store.UpsertBatchAsync(
            FirestoreCollections.CloudIncidents,
            incidents.Select(i => (i.Id.ToString(), i)),
            cancellationToken);

        var correlationService = services.GetService<ICloudIncidentCorrelationService>();
        if (correlationService is not null)
        {
            await correlationService.DetectAndGroupAsync(tenantId, cancellationToken);
        }
    }
}
