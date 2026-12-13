namespace MonitoringPlatform.Infrastructure.Persistence.Firebase;

/// <summary>
/// Canonical Cloud Firestore collection names used across the platform.
/// </summary>
public static class FirestoreCollections
{
    public const string Users = "users";
    public const string RefreshTokens = "refreshTokens";
    public const string Tenants = "tenants";
    public const string TenantSettings = "tenantSettings";
    public const string TenantStatusPageSettings = "tenantStatusPageSettings";
    public const string Customers = "customers";
    public const string CustomerCloudProviders = "customerCloudProviders";
    public const string Monitors = "monitors";
    public const string MonitorLogs = "monitorLogs";
    public const string AlertRules = "alertRules";
    public const string AlertHistories = "alertHistories";
    public const string AutomationRules = "automationRules";
    public const string NotificationChannelConfigs = "notificationChannelConfigs";
    public const string UserAlertPreferences = "userAlertPreferences";
    public const string UserNotifications = "userNotifications";
    public const string CloudProviders = "cloudProviders";
    public const string CloudIncidents = "cloudIncidents";
    public const string CloudIncidentCorrelations = "cloudIncidentCorrelations";
    public const string CloudIncidentEvents = "cloudIncidentEvents";
    public const string CloudIncidentGroups = "cloudIncidentGroups";
    public const string CloudIncidentImpacts = "cloudIncidentImpacts";
    public const string CloudAlertSubscriptions = "cloudAlertSubscriptions";
    public const string CloudProviderUptimeSnapshots = "cloudProviderUptimeSnapshots";
    public const string CloudStatusEventLogs = "cloudStatusEventLogs";
    public const string ServiceDependencies = "serviceDependencies";
    public const string SlaDefinitions = "slaDefinitions";
    public const string SlaReports = "slaReports";
    public const string MicrosoftIntegrations = "microsoftIntegrations";
}
