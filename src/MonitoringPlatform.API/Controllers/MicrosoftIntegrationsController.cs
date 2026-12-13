using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonitoringPlatform.Application.DTOs.Microsoft;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.API.Services;
using MonitoringPlatform.Domain.Enums;

namespace MonitoringPlatform.API.Controllers;

[ApiController]
[Route("api/microsoft-integration")]
[Authorize]
public class MicrosoftIntegrationsController : ControllerBase
{
    private readonly IFirestoreStore _store;
    private readonly ICurrentUserContext _currentUser;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MicrosoftGraphTenantService _graphService;

    public MicrosoftIntegrationsController(
        IFirestoreStore store,
        ICurrentUserContext currentUser,
        IHttpClientFactory httpClientFactory,
        MicrosoftGraphTenantService graphService)
    {
        _store = store;
        _currentUser = currentUser;
        _httpClientFactory = httpClientFactory;
        _graphService = graphService;
    }

    [HttpGet]
    public async Task<ActionResult<MicrosoftIntegrationResponse>> Get()
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Unauthorized();
        }

        var integrations = await _store.QueryAsync<MicrosoftIntegration>(
            FirestoreCollections.MicrosoftIntegrations,
            x => x.TenantId == _currentUser.TenantId);
        var integration = integrations.FirstOrDefault();

        if (integration == null)
        {
            return Ok(new MicrosoftIntegrationResponse
            {
                Configured = false
            });
        }

        return Ok(new MicrosoftIntegrationResponse
        {
            Configured = true,
            MicrosoftTenantId = integration.MicrosoftTenantId
        });
    }

    [HttpPost]
    public async Task<IActionResult> Save(
        [FromBody] SaveMicrosoftIntegrationRequest request)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.MicrosoftTenantId) ||
            string.IsNullOrWhiteSpace(request.ClientId) ||
            string.IsNullOrWhiteSpace(request.ClientSecret))
        {
            return BadRequest("Todos los campos son obligatorios.");
        }

        var integrations = await _store.QueryAsync<MicrosoftIntegration>(
            FirestoreCollections.MicrosoftIntegrations,
            x => x.TenantId == _currentUser.TenantId);
        var integration = integrations.FirstOrDefault();

        if (integration == null)
        {
            integration = new MicrosoftIntegration
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId,
                CreatedAtUtc = DateTime.UtcNow
            };
        }

        integration.MicrosoftTenantId = request.MicrosoftTenantId.Trim();
        integration.ClientId = request.ClientId.Trim();
        integration.ClientSecret = request.ClientSecret.Trim();

        await _store.UpsertAsync(
            FirestoreCollections.MicrosoftIntegrations,
            integration.Id.ToString(),
            integration);

        // Ensure CloudProviders exist for this tenant so the ingestion background service picks them up
        await EnsureMicrosoftCloudProvidersAsync(_currentUser.TenantId);

        return NoContent();
    }

    private async Task EnsureMicrosoftCloudProvidersAsync(Guid tenantId)
    {
        var now = DateTime.UtcNow;
        var microsoftSlugs = new[] { "microsoft-365", "power-platform" };

        var existingProviders = (await _store.QueryAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            x => x.TenantId == tenantId && microsoftSlugs.Contains(x.Slug)))
            .ToDictionary(x => x.Slug);

        if (!existingProviders.TryGetValue("microsoft-365", out var m365))
        {
            m365 = new CloudProvider
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Microsoft 365",
                Slug = "microsoft-365",
                LogoUrl = "https://res-1.cdn.office.net/files/fabric-cdn-prod_20230815.002/assets/brand-icons/product/svg/m365_24x1.svg",
                SourceType = CloudStatusSourceType.MicrosoftGraphServiceHealth,
                SourceUrl = "https://graph.microsoft.com/v1.0/admin/serviceAnnouncement/issues",
                StatusPageUrl = "https://admin.microsoft.com/Adminportal/Home#/servicehealth",
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now,
            };
        }
        else
        {
            m365.IsEnabled = true;
            m365.UpdatedAt = now;
        }

        await _store.UpsertAsync(FirestoreCollections.CloudProviders, m365.Id.ToString(), m365);

        if (!existingProviders.TryGetValue("power-platform", out var pp))
        {
            pp = new CloudProvider
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Power Platform",
                Slug = "power-platform",
                LogoUrl = "https://upload.wikimedia.org/wikipedia/commons/4/44/Microsoft_logo.svg",
                SourceType = CloudStatusSourceType.MicrosoftGraphServiceHealth,
                SourceUrl = "https://graph.microsoft.com/v1.0/admin/serviceAnnouncement/issues",
                StatusPageUrl = "https://admin.powerplatform.microsoft.com/health",
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now,
            };
        }
        else
        {
            pp.IsEnabled = true;
            pp.UpdatedAt = now;
        }

        await _store.UpsertAsync(FirestoreCollections.CloudProviders, pp.Id.ToString(), pp);
    }

    [HttpDelete]
    public async Task<IActionResult> Delete()
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Unauthorized();
        }

        var integrations = await _store.QueryAsync<MicrosoftIntegration>(
            FirestoreCollections.MicrosoftIntegrations,
            x => x.TenantId == _currentUser.TenantId);
        var integration = integrations.FirstOrDefault();

        if (integration == null)
        {
            return NotFound();
        }

        await _store.DeleteAsync(
            FirestoreCollections.MicrosoftIntegrations,
            integration.Id.ToString());

        // Disable associated CloudProviders and resolve their active incidents
        var now = DateTime.UtcNow;
        var microsoftSlugs = new[] { "microsoft-365", "power-platform" };
        var providers = await _store.QueryAsync<CloudProvider>(
            FirestoreCollections.CloudProviders,
            x => x.TenantId == _currentUser.TenantId && microsoftSlugs.Contains(x.Slug));

        foreach (var provider in providers)
        {
            provider.IsEnabled = false;
            provider.UpdatedAt = now;
            await _store.UpsertAsync(FirestoreCollections.CloudProviders, provider.Id.ToString(), provider);

            var activeIncidents = await _store.QueryAsync<CloudIncident>(
                FirestoreCollections.CloudIncidents,
                x => x.CloudProviderId == provider.Id && x.IsActive);

            foreach (var inc in activeIncidents)
            {
                inc.IsActive = false;
                inc.Status = CloudIncidentStatus.Resolved;
                var providerTime = inc.LastUpdatedAt != default ? inc.LastUpdatedAt : now;
                inc.ResolvedAt = providerTime;
                inc.LastUpdatedAt = providerTime;
                inc.UpdatedAt = now;
            }

            if (activeIncidents.Count > 0)
            {
                await _store.UpsertBatchAsync(
                    FirestoreCollections.CloudIncidents,
                    activeIncidents.Select(inc => (inc.Id.ToString(), inc)));
            }
        }

        return NoContent();
    }

    [HttpPost("test-connection")]
    public async Task<IActionResult> TestConnection()
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Unauthorized();
        }

        var integrations = await _store.QueryAsync<MicrosoftIntegration>(
            FirestoreCollections.MicrosoftIntegrations,
            x => x.TenantId == _currentUser.TenantId);
        var integration = integrations.FirstOrDefault();

        if (integration == null)
        {
            return BadRequest("No hay credenciales configuradas.");
        }

        var tokenUrl = $"https://login.microsoftonline.com/{integration.MicrosoftTenantId}/oauth2/v2.0/token";
        var client = _httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = integration.ClientId,
                ["client_secret"] = integration.ClientSecret,
                ["scope"] = "https://graph.microsoft.com/.default",
            }),
        };

        using var response = await client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var payload = await response.Content.ReadAsStringAsync();
            var backendStatus = response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                ? StatusCodes.Status400BadRequest
                : (int)response.StatusCode;
            return StatusCode(backendStatus, new { message = "No se pudo conectar con Microsoft Graph. Verifica TenantId, ClientId, ClientSecret y que la aplicación tenga permiso ServiceHealth.Read.All con consentimiento de administrador.", details = payload });
        }

        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var accessToken = document.RootElement.TryGetProperty("access_token", out var tokenElement)
            ? tokenElement.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return BadRequest(new { message = "Microsoft Graph no devolvió un token válido." });
        }

        return Ok(new { connected = true, message = "Conexión exitosa con Microsoft Graph." });
    }

    [HttpGet("incidents")]
    public async Task<ActionResult<IReadOnlyList<MicrosoftGraphIncidentDto>>> GetIncidents()
    {
        if (!_currentUser.IsAuthenticated)
        {
            return Unauthorized();
        }

        var integrations = await _store.QueryAsync<MicrosoftIntegration>(
            FirestoreCollections.MicrosoftIntegrations,
            x => x.TenantId == _currentUser.TenantId);
        var integration = integrations.FirstOrDefault();

        if (integration == null)
        {
            return BadRequest("No hay credenciales configuradas.");
        }

        try
        {
            var incidents = await _graphService.GetIncidentsAsync(
                integration.MicrosoftTenantId,
                integration.ClientId,
                integration.ClientSecret,
                CancellationToken.None);

            return Ok(incidents);
        }
        catch (Exception ex)
        {
            return StatusCode(502, new { message = ex.Message });
        }
    }
}