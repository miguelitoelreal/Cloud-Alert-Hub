using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using DomainMonitor = MonitoringPlatform.Domain.Entities.Monitor;

namespace MonitoringPlatform.API.Services;

/// <summary>
/// Loads optional declarative GitOps configuration from cloud-alert.yaml
/// (or CLOUD_ALERT_CONFIG_PATH) on startup to provision workspace, providers, and monitors.
/// </summary>
public static class DeclarativeConfigService
{
    public static async Task ApplyIfPresentAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var path = ResolveConfigPath(configuration);
        if (path is null)
        {
            return;
        }

        var lines = await File.ReadAllLinesAsync(path, cancellationToken);
        var parsed = ParseYaml(lines);

        var store = services.GetRequiredService<IFirestoreStore>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DeclarativeConfig");

        var now = DateTime.UtcNow;
        var slug = NormalizeSlug(parsed.WorkspaceSlug ?? parsed.WorkspaceName ?? "gitops-workspace");
        var workspaceName = string.IsNullOrWhiteSpace(parsed.WorkspaceName) ? "GitOps Workspace" : parsed.WorkspaceName.Trim();

        var existingTenants = await store.QueryAsync<Tenant>(
            FirestoreCollections.Tenants,
            t => string.Equals(t.Slug, slug, StringComparison.OrdinalIgnoreCase),
            cancellationToken);

        var tenant = existingTenants.FirstOrDefault();
        if (tenant is null)
        {
            tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = workspaceName,
                Slug = slug,
                CreatedAtUtc = now,
            };
            await store.UpsertAsync(FirestoreCollections.Tenants, tenant.Id.ToString(), tenant, cancellationToken);
        }

        if (parsed.Providers.Count > 0)
        {
            var existingProviders = await store.GetAllAsync<CloudProvider>(FirestoreCollections.CloudProviders, cancellationToken);
            foreach (var item in parsed.Providers)
            {
                if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.SourceUrl))
                {
                    continue;
                }

                var providerSlug = NormalizeSlug(item.Name);
                var existing = existingProviders.FirstOrDefault(p =>
                    p.TenantId == tenant.Id && string.Equals(p.Slug, providerSlug, StringComparison.OrdinalIgnoreCase));

                var sourceType = Enum.TryParse<CloudStatusSourceType>(item.SourceType, ignoreCase: true, out var st)
                    ? st
                    : CloudStatusSourceType.StatuspageApi;

                var provider = existing ?? new CloudProvider
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Id,
                    CreatedAt = now,
                };

                provider.Name = item.Name.Trim();
                provider.Slug = providerSlug;
                provider.SourceType = sourceType;
                provider.SourceUrl = item.SourceUrl.Trim();
                provider.StatusPageUrl = string.IsNullOrWhiteSpace(item.StatusPageUrl) ? item.SourceUrl.Trim() : item.StatusPageUrl.Trim();
                provider.IsEnabled = true;
                provider.UpdatedAt = now;

                await store.UpsertAsync(FirestoreCollections.CloudProviders, provider.Id.ToString(), provider, cancellationToken);
            }
        }

        if (parsed.Monitors.Count > 0)
        {
            var existingMonitors = await store.QueryAsync<DomainMonitor>(
                FirestoreCollections.Monitors,
                m => m.TenantId == tenant.Id,
                cancellationToken);

            foreach (var item in parsed.Monitors)
            {
                if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Url))
                {
                    continue;
                }

                var existing = existingMonitors.FirstOrDefault(m =>
                    string.Equals(m.Url, item.Url.Trim(), StringComparison.OrdinalIgnoreCase));

                var monitor = existing ?? new DomainMonitor
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Id,
                    Status = MonitorStatus.Unknown,
                    CreatedAt = now,
                };

                monitor.Name = item.Name.Trim();
                monitor.Url = item.Url.Trim();
                monitor.IntervalInSeconds = Math.Clamp(item.IntervalSeconds ?? 60, 10, 86400);
                monitor.UpdatedAt = now;

                await store.UpsertAsync(FirestoreCollections.Monitors, monitor.Id.ToString(), monitor, cancellationToken);
            }
        }

        logger.LogInformation(
            "Applied declarative config from {Path}: {Providers} providers, {Monitors} monitors for workspace {Slug}.",
            path,
            parsed.Providers.Count,
            parsed.Monitors.Count,
            slug);
    }

    private static string? ResolveConfigPath(IConfiguration configuration)
    {
        var configured = configuration["CLOUD_ALERT_CONFIG_PATH"] ?? Environment.GetEnvironmentVariable("CLOUD_ALERT_CONFIG_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return configured;
        }

        foreach (var candidate in new[] { "cloud-alert.yaml", "cloud-alert.yml", Path.Combine("config", "cloud-alert.yaml") })
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static string NormalizeSlug(string input)
    {
        var raw = string.Concat(input.Trim().ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        while (raw.Contains("--", StringComparison.Ordinal))
        {
            raw = raw.Replace("--", "-", StringComparison.Ordinal);
        }
        return string.IsNullOrWhiteSpace(raw.Trim('-')) ? "workspace" : raw.Trim('-');
    }

    private static ParsedConfig ParseYaml(string[] lines)
    {
        var result = new ParsedConfig();
        string section = string.Empty;
        ProviderSpec? currentProvider = null;
        MonitorSpec? currentMonitor = null;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Split('#')[0].TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var indent = line.TakeWhile(char.IsWhiteSpace).Count();
            var trimmed = line.Trim();

            if (indent == 0 && trimmed.EndsWith(':'))
            {
                section = trimmed.TrimEnd(':').ToLowerInvariant();
                currentProvider = null;
                currentMonitor = null;
                continue;
            }

            if (trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                var itemLine = trimmed[2..].Trim();
                if (section == "providers")
                {
                    currentProvider = new ProviderSpec();
                    result.Providers.Add(currentProvider);
                    ApplyKeyValue(itemLine, currentProvider);
                }
                else if (section == "monitors")
                {
                    currentMonitor = new MonitorSpec();
                    result.Monitors.Add(currentMonitor);
                    ApplyKeyValue(itemLine, currentMonitor);
                }
                continue;
            }

            if (section == "workspace")
            {
                var (k, v) = SplitKv(trimmed);
                if (k == "name") result.WorkspaceName = v;
                if (k == "slug") result.WorkspaceSlug = v;
            }
            else if (section == "providers" && currentProvider is not null)
            {
                ApplyKeyValue(trimmed, currentProvider);
            }
            else if (section == "monitors" && currentMonitor is not null)
            {
                ApplyKeyValue(trimmed, currentMonitor);
            }
        }

        return result;
    }

    private static void ApplyKeyValue(string line, ProviderSpec target)
    {
        var (k, v) = SplitKv(line);
        switch (k)
        {
            case "name": target.Name = v; break;
            case "sourcetype": target.SourceType = v; break;
            case "sourceurl": target.SourceUrl = v; break;
            case "statuspageurl": target.StatusPageUrl = v; break;
        }
    }

    private static void ApplyKeyValue(string line, MonitorSpec target)
    {
        var (k, v) = SplitKv(line);
        switch (k)
        {
            case "name": target.Name = v; break;
            case "url": target.Url = v; break;
            case "intervalseconds":
                if (int.TryParse(v, out var secs)) target.IntervalSeconds = secs;
                break;
        }
    }

    private static (string Key, string Value) SplitKv(string line)
    {
        var idx = line.IndexOf(':');
        if (idx <= 0) return (string.Empty, string.Empty);
        var key = line[..idx].Trim().ToLowerInvariant();
        var value = line[(idx + 1)..].Trim().Trim('"', '\'');
        return (key, value);
    }

    private sealed class ParsedConfig
    {
        public string? WorkspaceName { get; set; }
        public string? WorkspaceSlug { get; set; }
        public List<ProviderSpec> Providers { get; } = [];
        public List<MonitorSpec> Monitors { get; } = [];
    }

    private sealed class ProviderSpec
    {
        public string Name { get; set; } = string.Empty;
        public string SourceType { get; set; } = "StatuspageApi";
        public string SourceUrl { get; set; } = string.Empty;
        public string? StatusPageUrl { get; set; }
    }

    private sealed class MonitorSpec
    {
        public string Name { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public int? IntervalSeconds { get; set; }
    }
}
