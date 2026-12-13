using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence;

namespace MonitoringPlatform.API.Services
{
    public class NotificationDispatcher : INotificationDispatcher
    {
        private readonly IEmailService _emailService;
        private readonly IAlertHistoryRepository _historyRepository;
        private readonly ILogger<NotificationDispatcher> _logger;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ConcurrentDictionary<string, DateTime> _grouped = new();
        private static readonly TimeSpan GroupWindow = TimeSpan.FromMinutes(15);

        public NotificationDispatcher(
            IEmailService emailService,
            IAlertHistoryRepository historyRepository,
            ILogger<NotificationDispatcher> logger,
            IHttpClientFactory httpClientFactory)
        {
            _emailService = emailService;
            _historyRepository = historyRepository;
            _logger = logger;
            _httpClientFactory = httpClientFactory;
        }

        public async Task<bool> DispatchAsync(string email, string subject, string htmlBody, Guid tenantId, AlertType alertType, CancellationToken cancellationToken = default)
        {
            var success = await _emailService.SendEmailAsync(email, subject, htmlBody, tenantId);
            await _historyRepository.RecordAsync(new AlertHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                AlertRuleId = null,
                AlertType = alertType,
                Channel = AlertChannel.Email,
                Subject = subject,
                Message = htmlBody,
                RecipientEmail = email,
                SentAt = DateTime.UtcNow,
                IsSuccess = success,
                ErrorMessage = success ? null : "Falló el envío de email",
            });
            return success;
        }

        public async Task<bool> DispatchQuietAsync(string email, string subject, string htmlBody, Guid tenantId, AlertType alertType, int cooldownMinutes, bool groupSimilar = false, CancellationToken cancellationToken = default)
        {
            if (groupSimilar)
            {
                var key = $"{email}:{alertType}";
                if (_grouped.TryGetValue(key, out var lastSent) && DateTime.UtcNow - lastSent < GroupWindow)
                {
                    _logger.LogInformation("Grouped similar incident for {Email} on {AlertType}, skipping", email, alertType);
                    return false;
                }
                _grouped[key] = DateTime.UtcNow;
            }

            if (cooldownMinutes > 0)
            {
                var recentlySent = await _historyRepository.WasRecentlySentAsync(email, alertType, TimeSpan.FromMinutes(cooldownMinutes));
                if (recentlySent)
                {
                    _logger.LogInformation("Cooldown active for {Email} on {AlertType}, skipping", email, alertType);
                    return false;
                }
            }

            return await DispatchAsync(email, subject, htmlBody, tenantId, alertType, cancellationToken);
        }

        public async Task<bool> DispatchWebhookAsync(string url, object payload, Guid tenantId, AlertType alertType, CancellationToken cancellationToken = default)
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(15);
                var formattedPayload = FormatWebhookPayload(url, payload, alertType);
                var response = await client.PostAsJsonAsync(url, formattedPayload, cancellationToken);
                var success = response.IsSuccessStatusCode;
                await _historyRepository.RecordAsync(new AlertHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    AlertRuleId = null,
                    AlertType = alertType,
                    Channel = AlertChannel.Webhook,
                    Subject = $"Webhook to {url}",
                    Message = System.Text.Json.JsonSerializer.Serialize(payload),
                    RecipientEmail = url,
                    SentAt = DateTime.UtcNow,
                    IsSuccess = success,
                    ErrorMessage = success ? null : $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}",
                });
                return success;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Webhook dispatch failed for {Url}", url);
                await _historyRepository.RecordAsync(new AlertHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    AlertRuleId = null,
                    AlertType = alertType,
                    Channel = AlertChannel.Webhook,
                    Subject = $"Webhook to {url}",
                    Message = System.Text.Json.JsonSerializer.Serialize(payload),
                    RecipientEmail = url,
                    SentAt = DateTime.UtcNow,
                    IsSuccess = false,
                    ErrorMessage = ex.Message,
                });
                return false;
            }
        }

        private static object FormatWebhookPayload(string url, object payload, AlertType alertType)
        {
            var json = System.Text.Json.JsonSerializer.Serialize(payload);
            var summary = ExtractSummaryText(json, alertType);

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var host = uri.Host.ToLowerInvariant();
                if (host.Contains("discord.com") || host.Contains("discordapp.com"))
                {
                    return new
                    {
                        username = "Cloud Alert Hub",
                        content = summary,
                        embeds = new[]
                        {
                            new
                            {
                                title = $"Cloud Alert Hub · {alertType}",
                                description = summary,
                                color = alertType == AlertType.Test ? 2450411 : 15158332,
                                timestamp = DateTime.UtcNow.ToString("O"),
                            },
                        },
                    };
                }

                if (host.Contains("hooks.slack.com"))
                {
                    return new
                    {
                        text = $"[Cloud Alert Hub · {alertType}] {summary}",
                    };
                }

                if (host.Contains("webhook.office.com") || host.Contains("logic.azure.com"))
                {
                    return new
                    {
                        title = $"Cloud Alert Hub · {alertType}",
                        text = summary,
                    };
                }

                if (host.Contains("api.telegram.org"))
                {
                    return new
                    {
                        text = $"Cloud Alert Hub ({alertType}): {summary}",
                    };
                }
            }

            return payload;
        }

        private static string ExtractSummaryText(string json, AlertType alertType)
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.ValueKind == System.Text.Json.JsonValueKind.Object)
                {
                    foreach (var prop in new[] { "message", "summary", "title", "description", "text" })
                    {
                        if (root.TryGetProperty(prop, out var val) && val.ValueKind == System.Text.Json.JsonValueKind.String)
                        {
                            var text = val.GetString();
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                return text;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Fallback below
            }

            return $"Evento {alertType} registrado en Cloud Alert Hub.";
        }
    }
}
