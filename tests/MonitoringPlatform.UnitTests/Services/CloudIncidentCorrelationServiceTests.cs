using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MonitoringPlatform.API.Services;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using MonitoringPlatform.Infrastructure.Repositories.Firestore;
using Xunit;

namespace MonitoringPlatform.UnitTests.Services;

public class CloudIncidentCorrelationServiceTests
{
    private static FirestoreStore CreateStore() =>
        new(Options.Create(new FirebaseOptions()), NullLogger<FirestoreStore>.Instance);

    [Fact]
    public async Task DetectAndGroupAsync_ShouldCorrelateIncidentsByRegionAndServices()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var incident1Id = Guid.NewGuid();
        var incident2Id = Guid.NewGuid();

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
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, incident1Id.ToString(), new CloudIncident
        {
            Id = incident1Id,
            CloudProviderId = providerId,
            ExternalId = "aws-1",
            Title = "EC2 outage in us-east-1",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Critical,
            Status = CloudIncidentStatus.Investigating,
            Region = "us-east-1",
            AffectedServicesJson = "[\"EC2\",\"RDS\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = true,
            OccurredAt = now.AddMinutes(-30),
            LastUpdatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, incident2Id.ToString(), new CloudIncident
        {
            Id = incident2Id,
            CloudProviderId = providerId,
            ExternalId = "aws-2",
            Title = "RDS degradation in us-east-1",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Major,
            Status = CloudIncidentStatus.Investigating,
            Region = "us-east-1",
            AffectedServicesJson = "[\"RDS\",\"Lambda\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = true,
            OccurredAt = now.AddMinutes(-20),
            LastUpdatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });

        var groupRepo = new FirestoreCloudIncidentGroupRepository(store);
        var service = new CloudIncidentCorrelationService(store, groupRepo);
        var groups = await service.DetectAndGroupAsync(tenantId);

        Assert.NotEmpty(groups);
        Assert.All(groups, g => Assert.True(g.Correlations.Count >= 2));
    }

    [Fact]
    public async Task DetectForRecentIncidentsAsync_ShouldCreateGroupsForRecentOnly()
    {
        var store = CreateStore();
        var now = DateTime.UtcNow;
        var tenantId = Guid.NewGuid();
        var providerId = Guid.NewGuid();
        var oldId = Guid.NewGuid();
        var new1Id = Guid.NewGuid();
        var new2Id = Guid.NewGuid();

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
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, oldId.ToString(), new CloudIncident
        {
            Id = oldId,
            CloudProviderId = providerId,
            ExternalId = "old-1",
            Title = "Old incident",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Critical,
            Status = CloudIncidentStatus.Resolved,
            Region = "us-east-1",
            AffectedServicesJson = "[\"EC2\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = false,
            OccurredAt = now.AddDays(-2),
            LastUpdatedAt = now.AddDays(-2),
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddDays(-2),
        });
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, new1Id.ToString(), new CloudIncident
        {
            Id = new1Id,
            CloudProviderId = providerId,
            ExternalId = "new-1",
            Title = "EC2 issue",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Critical,
            Status = CloudIncidentStatus.Investigating,
            Region = "us-east-1",
            AffectedServicesJson = "[\"EC2\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = true,
            OccurredAt = now.AddMinutes(-10),
            LastUpdatedAt = now,
            CreatedAt = now.AddMinutes(-10),
            UpdatedAt = now.AddMinutes(-10),
        });
        await store.UpsertAsync(FirestoreCollections.CloudIncidents, new2Id.ToString(), new CloudIncident
        {
            Id = new2Id,
            CloudProviderId = providerId,
            ExternalId = "new-2",
            Title = "EC2 problem",
            Description = "Desc",
            Severity = CloudIncidentSeverity.Major,
            Status = CloudIncidentStatus.Investigating,
            Region = "us-east-1",
            AffectedServicesJson = "[\"EC2\"]",
            Source = "S",
            OfficialUrl = "https://example.com",
            IsActive = true,
            OccurredAt = now.AddMinutes(-5),
            LastUpdatedAt = now,
            CreatedAt = now.AddMinutes(-5),
            UpdatedAt = now.AddMinutes(-5),
        });

        var groupRepo = new FirestoreCloudIncidentGroupRepository(store);
        var service = new CloudIncidentCorrelationService(store, groupRepo);
        await service.DetectForRecentIncidentsAsync();

        var groups = await service.GetActiveGroupsAsync(tenantId);
        Assert.NotEmpty(groups);
    }
}
