using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MonitoringPlatform.API.Services;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using MonitoringPlatform.Infrastructure.Repositories.Firestore;
using Xunit;

namespace MonitoringPlatform.UnitTests.Services;

public class CloudImpactAssessmentServiceTests
{
    private static FirestoreStore CreateStore() =>
        new(Options.Create(new FirebaseOptions()), NullLogger<FirestoreStore>.Instance);

    [Fact]
    public async Task AssessImpactAsync_ShouldDetectProviderMatch()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var incidentId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();

        await store.UpsertAsync(FirestoreCollections.Tenants, tenantId.ToString(), new Tenant { Id = tenantId, Name = "T", Slug = "t", CreatedAtUtc = now });
        await store.UpsertAsync(FirestoreCollections.CloudProviders, providerId.ToString(), new CloudProvider
        {
            Id = providerId,
            TenantId = tenantId,
            Name = "AWS",
            Slug = "aws",
            LogoUrl = "https://example.com/aws.png",
            SourceType = CloudStatusSourceType.StatuspageApi,
            SourceUrl = "https://status.aws.amazon.com",
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, incidentId.ToString(), new CloudIncident
        {
            Id = incidentId,
            CloudProviderId = providerId,
            ExternalId = "aws-1",
            Title = "EC2 outage",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Critical,
            Status = CloudIncidentStatus.Investigating,
            Region = "us-east-1",
            AffectedServicesJson = "[\"EC2\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = true,
            OccurredAt = now,
            LastUpdatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await store.UpsertAsync(FirestoreCollections.Monitors, monitorId.ToString(), new MonitoringPlatform.Domain.Entities.Monitor
        {
            Id = monitorId,
            TenantId = tenantId,
            Name = "AWS API Monitor",
            Url = "https://aws.amazon.com/api",
            IntervalInSeconds = 60,
            Status = MonitorStatus.Online,
            CreatedAt = now,
            UpdatedAt = now,
        });

        var impactRepo = new FirestoreCloudIncidentImpactRepository(store);
        var service = new CloudImpactAssessmentService(store, impactRepo);
        var impacts = await service.AssessImpactAsync(tenantId, incidentId);

        Assert.NotEmpty(impacts);
        Assert.All(impacts, i => Assert.True(i.ImpactLevel > ImpactLevel.None));
    }

    [Fact]
    public async Task AssessImpactAsync_ShouldReturnEmpty_WhenNoMatch()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var incidentId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();

        await store.UpsertAsync(FirestoreCollections.Tenants, tenantId.ToString(), new Tenant { Id = tenantId, Name = "T", Slug = "t", CreatedAtUtc = now });
        await store.UpsertAsync(FirestoreCollections.CloudProviders, providerId.ToString(), new CloudProvider
        {
            Id = providerId,
            TenantId = tenantId,
            Name = "Azure",
            Slug = "azure",
            LogoUrl = "https://example.com/azure.png",
            SourceType = CloudStatusSourceType.StatuspageApi,
            SourceUrl = "https://status.azure.com",
            IsEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, incidentId.ToString(), new CloudIncident
        {
            Id = incidentId,
            CloudProviderId = providerId,
            ExternalId = "az-1",
            Title = "Azure VM issue",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Critical,
            Status = CloudIncidentStatus.Investigating,
            Region = "west-us",
            AffectedServicesJson = "[\"VM\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = true,
            OccurredAt = now,
            LastUpdatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await store.UpsertAsync(FirestoreCollections.Monitors, monitorId.ToString(), new MonitoringPlatform.Domain.Entities.Monitor
        {
            Id = monitorId,
            TenantId = tenantId,
            Name = "GitHub API",
            Url = "https://api.github.com",
            IntervalInSeconds = 60,
            Status = MonitorStatus.Online,
            CreatedAt = now,
            UpdatedAt = now,
        });

        var impactRepo = new FirestoreCloudIncidentImpactRepository(store);
        var service = new CloudImpactAssessmentService(store, impactRepo);
        var impacts = await service.AssessImpactAsync(tenantId, incidentId);

        Assert.Empty(impacts);
    }
}
