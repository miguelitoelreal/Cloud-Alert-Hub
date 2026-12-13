using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MonitoringPlatform.API.Services;
using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using DomainMonitor = MonitoringPlatform.Domain.Entities.Monitor;

namespace MonitoringPlatform.IntegrationTests.TestHelpers;

public sealed class ApiWebApplicationFactory : WebApplicationFactory<Program>, IAsyncDisposable
{
    private static readonly Guid SeedTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly ResettableFirestoreStore _store = new();
    private readonly HttpMessageHandler? _translationMessageHandler;

    public ApiWebApplicationFactory(HttpMessageHandler? translationMessageHandler = null)
    {
        _translationMessageHandler = translationMessageHandler;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("CloudStatus:Enabled", "false");
        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
        });

        builder.ConfigureServices(services =>
        {
            var monitoringHostedServiceDescriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
                && d.ImplementationType == typeof(MonitoringBackgroundService));

            if (monitoringHostedServiceDescriptor is not null)
            {
                services.Remove(monitoringHostedServiceDescriptor);
            }

            var cloudStatusHostedServiceDescriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
                && d.ImplementationType == typeof(CloudStatusIngestionService));

            if (cloudStatusHostedServiceDescriptor is not null)
            {
                services.Remove(cloudStatusHostedServiceDescriptor);
            }

            services.RemoveAll<IFirestoreStore>();
            services.AddSingleton<IFirestoreStore>(_store);

            if (_translationMessageHandler is not null)
            {
                services.AddHttpClient("CloudStatusHttpClient")
                    .ConfigurePrimaryHttpMessageHandler(() => _translationMessageHandler);
            }
        });
    }

    public Task ResetDatabaseAsync()
    {
        _store.Reset();
        return Task.CompletedTask;
    }

    public async Task<(HttpClient Client, AuthResponseDto Session)> CreateAuthenticatedClientAsync(
        string name = "Integration User",
        string email = "integration@example.com",
        string password = "Password1")
    {
        var client = CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequestDto
        {
            Name = name,
            Email = email,
            Password = password,
        });

        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        if (session is null)
        {
            throw new InvalidOperationException("No se pudo crear la sesión autenticada de prueba.");
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        await MoveSeededResourcesToTenantAsync(session.User.TenantId);
        return (client, session);
    }

    public async Task SeedAsync(params object[] entities)
    {
        await EnsureSeedTenantAsync();
        foreach (var entity in entities)
        {
            switch (entity)
            {
                case DomainMonitor monitor:
                    if (monitor.TenantId == Guid.Empty)
                    {
                        monitor.TenantId = SeedTenantId;
                    }
                    if (monitor.Id == Guid.Empty)
                    {
                        monitor.Id = Guid.NewGuid();
                    }
                    await _store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor);
                    break;

                case MonitorLog log:
                    if (log.Id == Guid.Empty)
                    {
                        log.Id = Guid.NewGuid();
                    }
                    await _store.UpsertAsync(FirestoreCollections.MonitorLogs, log.Id.ToString(), log);
                    break;

                case CloudProvider provider:
                    if (provider.TenantId == Guid.Empty)
                    {
                        provider.TenantId = SeedTenantId;
                    }
                    if (provider.Id == Guid.Empty)
                    {
                        provider.Id = Guid.NewGuid();
                    }
                    await _store.UpsertAsync(FirestoreCollections.CloudProviders, provider.Id.ToString(), provider);
                    break;

                case CloudIncident incident:
                    if (incident.Id == Guid.Empty)
                    {
                        incident.Id = Guid.NewGuid();
                    }
                    await _store.UpsertAsync(FirestoreCollections.CloudIncidents, incident.Id.ToString(), incident);
                    break;

                case Tenant tenant:
                    if (tenant.Id == Guid.Empty)
                    {
                        tenant.Id = Guid.NewGuid();
                    }
                    await _store.UpsertAsync(FirestoreCollections.Tenants, tenant.Id.ToString(), tenant);
                    break;

                default:
                    throw new NotSupportedException($"Unsupported seed entity type: {entity.GetType().Name}");
            }
        }
    }

    private async Task EnsureSeedTenantAsync()
    {
        var existing = await _store.GetByIdAsync<Tenant>(FirestoreCollections.Tenants, SeedTenantId.ToString());
        if (existing is not null)
        {
            return;
        }

        await _store.UpsertAsync(FirestoreCollections.Tenants, SeedTenantId.ToString(), new Tenant
        {
            Id = SeedTenantId,
            Name = "Integration Workspace",
            Slug = "integration-workspace",
            CreatedAtUtc = DateTime.UtcNow,
        });
    }

    private async Task MoveSeededResourcesToTenantAsync(Guid tenantId)
    {
        var monitors = await _store.QueryAsync<DomainMonitor>(
            FirestoreCollections.Monitors,
            x => x.TenantId == SeedTenantId);
        foreach (var monitor in monitors)
        {
            monitor.TenantId = tenantId;
            await _store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor);
        }

        var providers = await _store.QueryAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            x => x.TenantId == SeedTenantId);
        foreach (var provider in providers)
        {
            provider.TenantId = tenantId;
            await _store.UpsertAsync(FirestoreCollections.CloudProviders, provider.Id.ToString(), provider);
        }
    }

    public Task<T?> FindAsync<T>(params object[] keyValues) where T : class
    {
        if (keyValues.Length == 0 || keyValues[0] is null)
        {
            return Task.FromResult<T?>(null);
        }

        var collection = ResolveCollection<T>();
        return _store.GetByIdAsync<T>(collection, keyValues[0].ToString()!);
    }

    private static string ResolveCollection<T>() where T : class => typeof(T) switch
    {
        var t when t == typeof(DomainMonitor) => FirestoreCollections.Monitors,
        var t when t == typeof(MonitorLog) => FirestoreCollections.MonitorLogs,
        var t when t == typeof(CloudProvider) => FirestoreCollections.CloudProviders,
        var t when t == typeof(CloudIncident) => FirestoreCollections.CloudIncidents,
        var t when t == typeof(Tenant) => FirestoreCollections.Tenants,
        _ => throw new NotSupportedException($"Unsupported entity type: {typeof(T).Name}"),
    };

    public new ValueTask DisposeAsync() => base.DisposeAsync();

    private sealed class ResettableFirestoreStore : IFirestoreStore
    {
        private FirestoreStore _inner = CreateInnerStore();

        public bool IsFirestoreConnected => _inner.IsFirestoreConnected;

        public void Reset() => _inner = CreateInnerStore();

        public Task<T?> GetByIdAsync<T>(string collection, string id, CancellationToken ct = default) where T : class =>
            _inner.GetByIdAsync<T>(collection, id, ct);

        public Task<IReadOnlyList<T>> GetAllAsync<T>(string collection, CancellationToken ct = default) where T : class =>
            _inner.GetAllAsync<T>(collection, ct);

        public Task<IReadOnlyList<T>> QueryAsync<T>(string collection, Func<T, bool> predicate, CancellationToken ct = default) where T : class =>
            _inner.QueryAsync(collection, predicate, ct);

        public Task UpsertAsync<T>(string collection, string id, T entity, CancellationToken ct = default) where T : class =>
            _inner.UpsertAsync(collection, id, entity, ct);

        public Task UpsertBatchAsync<T>(string collection, IEnumerable<(string Id, T Entity)> items, CancellationToken ct = default) where T : class =>
            _inner.UpsertBatchAsync(collection, items, ct);

        public Task DeleteAsync(string collection, string id, CancellationToken ct = default) =>
            _inner.DeleteAsync(collection, id, ct);

        private static FirestoreStore CreateInnerStore() =>
            new(Options.Create(new FirebaseOptions()), NullLogger<FirestoreStore>.Instance);
    }
}
