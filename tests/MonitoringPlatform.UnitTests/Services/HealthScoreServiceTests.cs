using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MonitoringPlatform.API.Services;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using Xunit;

namespace MonitoringPlatform.UnitTests.Services;

public class HealthScoreServiceTests
{
    private static FirestoreStore CreateStore() =>
        new(Options.Create(new FirebaseOptions()), NullLogger<FirestoreStore>.Instance);

    [Fact]
    public async Task CalculateTenantScoreAsync_NoMonitors_Returns100()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        await store.UpsertAsync(FirestoreCollections.Tenants, tenantId.ToString(), new Tenant { Id = tenantId, Name = "T", Slug = "t", CreatedAtUtc = now });

        var service = new HealthScoreService(store);
        var score = await service.CalculateTenantScoreAsync(tenantId);

        Assert.Equal(100m, score);
    }

    [Fact]
    public async Task CalculateTenantScoreAsync_AllOnline_ReturnsHighScore()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();
        await store.UpsertAsync(FirestoreCollections.Tenants, tenantId.ToString(), new Tenant { Id = tenantId, Name = "T", Slug = "t", CreatedAtUtc = now });
        await store.UpsertAsync(FirestoreCollections.Monitors, monitorId.ToString(), new MonitoringPlatform.Domain.Entities.Monitor
        {
            Id = monitorId,
            TenantId = tenantId,
            Name = "API",
            Url = "https://api.example.com",
            IntervalInSeconds = 60,
            Status = MonitorStatus.Online,
            CreatedAt = now,
            UpdatedAt = now,
        });

        var service = new HealthScoreService(store);
        var score = await service.CalculateTenantScoreAsync(tenantId);

        Assert.True(score > 80m);
    }

    [Fact]
    public async Task CalculateTenantScoreAsync_OfflineMonitor_ReducesScore()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();
        await store.UpsertAsync(FirestoreCollections.Tenants, tenantId.ToString(), new Tenant { Id = tenantId, Name = "T", Slug = "t", CreatedAtUtc = now });
        await store.UpsertAsync(FirestoreCollections.Monitors, monitorId.ToString(), new MonitoringPlatform.Domain.Entities.Monitor
        {
            Id = monitorId,
            TenantId = tenantId,
            Name = "API",
            Url = "https://api.example.com",
            IntervalInSeconds = 60,
            Status = MonitorStatus.Offline,
            CreatedAt = now,
            UpdatedAt = now,
        });

        var service = new HealthScoreService(store);
        var score = await service.CalculateTenantScoreAsync(tenantId);

        Assert.True(score < 100m);
    }
}
