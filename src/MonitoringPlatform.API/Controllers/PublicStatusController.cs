using System.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using DomainMonitor = MonitoringPlatform.Domain.Entities.Monitor;

namespace MonitoringPlatform.API.Controllers;

[AllowAnonymous]
[ApiController]
[Route("api/public/status")]
public class PublicStatusController : ControllerBase
{
    private readonly IFirestoreStore _store;

    public PublicStatusController(IFirestoreStore store)
    {
        _store = store;
    }

    [HttpGet("{tenantSlug}")]
    public async Task<IActionResult> GetPublicStatus(string tenantSlug, CancellationToken cancellationToken)
    {
        var summary = await BuildSummaryAsync(tenantSlug, cancellationToken);
        if (summary is null)
        {
            return NotFound(new { message = "Workspace no encontrado." });
        }

        return Ok(summary);
    }

    [HttpGet("{tenantSlug}/badge.svg")]
    public async Task<IActionResult> GetStatusBadgeSvg(string tenantSlug, CancellationToken cancellationToken)
    {
        var summary = await BuildSummaryAsync(tenantSlug, cancellationToken);
        var label = "status";
        var (statusText, color) = summary?.OverallStatus switch
        {
            "outage" => ("outage", "#e11d48"),
            "degraded" => ("degraded", "#d97706"),
            "operational" => ("operational", "#059669"),
            _ => ("unknown", "#52525b"),
        };

        var safeText = SecurityElement.Escape(statusText) ?? "unknown";
        var leftWidth = 52;
        var rightWidth = Math.Max(68, safeText.Length * 7 + 16);
        var totalWidth = leftWidth + rightWidth;

        var svg = $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{totalWidth}" height="20" role="img" aria-label="{label}: {safeText}">
              <linearGradient id="s" x2="0" y2="100%">
                <stop offset="0" stop-color="#bbb" stop-opacity=".1"/>
                <stop offset="1" stop-opacity=".1"/>
              </linearGradient>
              <clipPath id="r">
                <rect width="{totalWidth}" height="20" rx="3" fill="#fff"/>
              </clipPath>
              <g clip-path="url(#r)">
                <rect width="{leftWidth}" height="20" fill="#27272a"/>
                <rect x="{leftWidth}" width="{rightWidth}" height="20" fill="{color}"/>
                <rect width="{totalWidth}" height="20" fill="url(#s)"/>
              </g>
              <g fill="#fff" text-anchor="middle" font-family="Verdana,Geneva,DejaVu Sans,sans-serif" font-size="11">
                <text x="{leftWidth / 2}" y="14">{label}</text>
                <text x="{leftWidth + rightWidth / 2}" y="14">{safeText}</text>
              </g>
            </svg>
            """;

        Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
        return Content(svg, "image/svg+xml; charset=utf-8");
    }

    private async Task<PublicStatusSummary?> BuildSummaryAsync(string tenantSlug, CancellationToken cancellationToken)
    {
        var normalized = tenantSlug.Trim().ToLowerInvariant();
        var tenants = await _store.QueryAsync<Tenant>(
            FirestoreCollections.Tenants,
            t => string.Equals(t.Slug, normalized, StringComparison.OrdinalIgnoreCase),
            cancellationToken);

        var tenant = tenants.FirstOrDefault();
        if (tenant is null)
        {
            return null;
        }

        var monitors = await _store.QueryAsync<DomainMonitor>(
            FirestoreCollections.Monitors,
            m => m.TenantId == tenant.Id,
            cancellationToken);

        var activeIncidents = await _store.QueryAsync<CloudIncident>(
            FirestoreCollections.CloudIncidents,
            i => i.IsActive,
            cancellationToken);

        var providers = (await _store.GetAllAsync<CloudProvider>(FirestoreCollections.CloudProviders, cancellationToken))
            .ToDictionary(p => p.Id, p => p.Name);

        var totalMonitors = monitors.Count;
        var offlineMonitors = monitors.Count(m => m.Status == MonitorStatus.Offline);
        var onlineMonitors = monitors.Count(m => m.Status == MonitorStatus.Online);

        var overallStatus = offlineMonitors > 0
            ? "outage"
            : activeIncidents.Count > 0
                ? "degraded"
                : "operational";

        var publicMonitors = monitors
            .OrderBy(m => m.Name)
            .Select(m => new PublicMonitorItem(
                m.Name,
                m.Status.ToString().ToLowerInvariant(),
                m.IntervalInSeconds,
                m.UpdatedAt))
            .ToList();

        var publicIncidents = activeIncidents
            .OrderByDescending(i => i.OccurredAt)
            .Take(10)
            .Select(i => new PublicIncidentItem(
                providers.TryGetValue(i.CloudProviderId, out var pName) ? pName : "Cloud",
                i.Title,
                i.Severity.ToString().ToLowerInvariant(),
                i.Region ?? string.Empty,
                i.OccurredAt))
            .ToList();

        return new PublicStatusSummary(
            tenant.Name,
            tenant.Slug,
            overallStatus,
            totalMonitors,
            onlineMonitors,
            offlineMonitors,
            activeIncidents.Count,
            DateTime.UtcNow,
            publicMonitors,
            publicIncidents);
    }

    private sealed record PublicMonitorItem(
        string Name,
        string Status,
        int IntervalSeconds,
        DateTime UpdatedAtUtc);

    private sealed record PublicIncidentItem(
        string ProviderName,
        string Title,
        string Severity,
        string Region,
        DateTime OccurredAtUtc);

    private sealed record PublicStatusSummary(
        string WorkspaceName,
        string Slug,
        string OverallStatus,
        int TotalMonitors,
        int OnlineMonitors,
        int OfflineMonitors,
        int ActiveCloudIncidents,
        DateTime CheckedAtUtc,
        IReadOnlyList<PublicMonitorItem> Monitors,
        IReadOnlyList<PublicIncidentItem> ActiveIncidents);
}
