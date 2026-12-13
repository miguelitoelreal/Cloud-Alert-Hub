using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MonitoringPlatform.API.Configurations;
using MonitoringPlatform.API.Hubs;
using MonitoringPlatform.API.Middlewares;
using MonitoringPlatform.API.Services;
using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Application.Services;
using MonitoringPlatform.Infrastructure.CloudStatus;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;
using MonitoringPlatform.Infrastructure.Repositories.Firestore;

var builder = WebApplication.CreateBuilder(args);

const string CorsPolicyName = "FrontendDev";

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ICurrentUserContext, CurrentUserContext>();

builder.Services.AddProblemDetails();
builder.Services.Configure<MonitoringEngineOptions>(
    builder.Configuration.GetSection("MonitoringEngine"));
builder.Services.Configure<CloudStatusOptions>(
    builder.Configuration.GetSection("CloudStatus"));
builder.Services.Configure<MicrosoftGraphOptions>(
    builder.Configuration.GetSection("MicrosoftGraph"));
builder.Services.Configure<JwtOptions>(
    builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<EmailOptions>(
    builder.Configuration.GetSection("Email"));
builder.Services.Configure<FirebaseOptions>(
    builder.Configuration.GetSection(FirebaseOptions.SectionName));
builder.Services.AddSingleton<IFirestoreStore, FirestoreStore>();

builder.Services.AddHttpClient("MonitorHttpClient")
    .ConfigureHttpClient((sp, client) =>
    {
        var options = sp.GetRequiredService<IOptions<MonitoringEngineOptions>>().Value;
        client.Timeout = TimeSpan.FromSeconds(options.HttpTimeoutSeconds);
    });

builder.Services.AddHttpClient("CloudStatusHttpClient")
    .ConfigureHttpClient((sp, client) =>
    {
        var options = sp.GetRequiredService<IOptions<CloudStatusOptions>>().Value;
        client.Timeout = TimeSpan.FromSeconds(options.HttpTimeoutSeconds);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CloudAlertHub/1.0");
    });

builder.Services.AddHostedService<MonitoringPlatform.API.Services.MonitoringBackgroundService>();
builder.Services.AddHostedService<MonitoringPlatform.API.Services.CloudStatusIngestionService>();

builder.Services.AddScoped<MicrosoftGraphTenantService>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeJsonConverter());
    });
builder.Services.AddHttpContextAccessor();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR();
builder.Services.AddMemoryCache();

var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = "CloudAlertHub_";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("auth", opt =>
    {
        opt.PermitLimit = 10;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("translate", opt =>
    {
        opt.PermitLimit = 20;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });
    options.AddFixedWindowLimiter("general", opt =>
    {
        opt.PermitLimit = 100;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 2;
    });
    options.RejectionStatusCode = 429;
});

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy
                .WithOrigins(
                    "http://localhost:5173",
                    "http://localhost:5174",
                    "http://localhost:5175")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
        else
        {
            // En producción (Render), permitir cualquier origen para evitar bloqueos
            // El frontend y backend pueden estar en subdominios diferentes de onrender.com
            policy
                .AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret));

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = signingKey,
            ClockSkew = TimeSpan.FromSeconds(30),
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrWhiteSpace(accessToken)
                    && path.StartsWithSegments("/hubs/monitoring"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<IMonitorRepository, FirestoreMonitorRepository>();
builder.Services.AddScoped<IMonitorLogRepository, FirestoreMonitorLogRepository>();
builder.Services.AddScoped<IDashboardRepository, FirestoreDashboardRepository>();
builder.Services.AddScoped<IMonitorExecutionRepository, FirestoreMonitorExecutionRepository>();
builder.Services.AddScoped<ICloudStatusRepository, FirestoreCloudStatusRepository>();
builder.Services.AddScoped<ICloudStatusIngestionRepository, FirestoreCloudStatusIngestionRepository>();
builder.Services.AddScoped<IAlertRuleRepository, FirestoreAlertRuleRepository>();
builder.Services.AddScoped<IAlertHistoryRepository, FirestoreAlertHistoryRepository>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IAlertNotificationService, AlertNotificationService>();
builder.Services.AddScoped<ICurrentUserContext, CurrentUserContext>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, StatuspageCloudStatusSourceAdapter>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, OpenAiJsonCloudStatusSourceAdapter>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, RssCloudStatusSourceAdapter>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, AtomCloudStatusSourceAdapter>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, MicrosoftGraphCloudStatusSourceAdapter>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, AzureCloudStatusSourceAdapter>();
builder.Services.AddScoped<ICloudStatusSourceAdapter, GcpCloudStatusSourceAdapter>();
builder.Services.AddScoped<MonitorService>();
builder.Services.AddScoped<MonitorLogService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<MonitoringExecutionService>();
builder.Services.AddScoped<CloudStatusService>();
builder.Services.AddScoped<CloudStatusIngestionCoordinator>();
builder.Services.AddScoped<MonitoringPlatform.API.Services.CloudStatusTranslationService>();
builder.Services.AddScoped<NetworkInfoService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<UserAlertPreferenceService>();
builder.Services.AddScoped<IEmailTemplateRenderer, EmailTemplateRenderer>();
builder.Services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
builder.Services.AddHostedService<SummaryDigestBackgroundService>();

builder.Services.AddScoped<ICloudIncidentEventRepository, FirestoreCloudIncidentEventRepository>();
builder.Services.AddScoped<ICloudIncidentGroupRepository, FirestoreCloudIncidentGroupRepository>();
builder.Services.AddScoped<ICloudIncidentImpactRepository, FirestoreCloudIncidentImpactRepository>();
builder.Services.AddScoped<ICloudAlertSubscriptionRepository, FirestoreCloudAlertSubscriptionRepository>();
builder.Services.AddScoped<ITenantStatusPageSettingsRepository, FirestoreTenantStatusPageSettingsRepository>();
builder.Services.AddScoped<IServiceDependencyRepository, FirestoreServiceDependencyRepository>();
builder.Services.AddScoped<ISlaDefinitionRepository, FirestoreSlaDefinitionRepository>();
builder.Services.AddScoped<ISlaReportRepository, FirestoreSlaReportRepository>();
builder.Services.AddScoped<IAutomationRuleRepository, FirestoreAutomationRuleRepository>();
builder.Services.AddScoped<INotificationChannelConfigRepository, FirestoreNotificationChannelConfigRepository>();
builder.Services.AddScoped<ICloudProviderUptimeSnapshotRepository, FirestoreCloudProviderUptimeSnapshotRepository>();
builder.Services.AddScoped<ICloudStatusEventLogRepository, FirestoreCloudStatusEventLogRepository>();

// Cloud Status Enterprise services
builder.Services.AddScoped<ICloudIncidentCorrelationService, MonitoringPlatform.API.Services.CloudIncidentCorrelationService>();
builder.Services.AddScoped<ICloudImpactAssessmentService, MonitoringPlatform.API.Services.CloudImpactAssessmentService>();
builder.Services.AddScoped<ICloudStatusAnalyticsService, MonitoringPlatform.API.Services.CloudStatusAnalyticsService>();
builder.Services.AddScoped<ICloudProviderDetailService, MonitoringPlatform.API.Services.CloudProviderDetailService>();
builder.Services.AddScoped<ICloudStatusEventPublisher, CloudStatusEventPublisher>();
builder.Services.AddScoped<IHealthScoreService, MonitoringPlatform.API.Services.HealthScoreService>();
builder.Services.AddHostedService<CloudProviderUptimeSnapshotBackgroundService>();

var app = builder.Build();

try
{
    using var scope = app.Services.CreateScope();
    var cloudOptions = scope.ServiceProvider.GetRequiredService<IOptions<CloudStatusOptions>>();
    if (cloudOptions.Value.Enabled && cloudOptions.Value.Providers.Count > 0)
    {
        var ingestionRepo = scope.ServiceProvider.GetRequiredService<ICloudStatusIngestionRepository>();
        var seeds = cloudOptions.Value.Providers.Select(p => new CloudProviderSeedDto
        {
            Name = p.Name,
            Slug = p.Slug,
            LogoUrl = p.LogoUrl,
            SourceType = p.SourceType,
            SourceUrl = p.SourceUrl,
            StatusPageUrl = p.StatusPageUrl,
            MetadataJson = p.MetadataJson,
            IsEnabled = p.IsEnabled,
        }).ToList();
        await ingestionRepo.SyncProvidersAsync(seeds, CancellationToken.None);
    }

    await MonitoringPlatform.API.Services.DemoSeedService.SeedIfEnabledAsync(
        scope.ServiceProvider,
        builder.Configuration);

    await MonitoringPlatform.API.Services.DeclarativeConfigService.ApplyIfPresentAsync(
        scope.ServiceProvider,
        builder.Configuration);
}
catch (Exception ex)
{
    Console.WriteLine($"[Startup] Firestore cloud providers sync failed: {ex.Message}");
}

app.UseCors(CorsPolicyName);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Serve frontend static files in production
if (!app.Environment.IsDevelopment())
{
    app.UseDefaultFiles();
    app.UseStaticFiles();

    // SPA fallback: serve index.html for any non-API route (React Router)
    app.MapFallbackToFile("index.html");
}

app.MapControllers();
app.MapHub<MonitoringHub>("/hubs/monitoring");

app.Run();

public partial class Program;
