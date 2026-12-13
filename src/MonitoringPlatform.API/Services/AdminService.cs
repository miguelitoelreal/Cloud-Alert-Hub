using System.Security.Cryptography;
using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Services
{
    public class AdminService
    {
        private readonly IFirestoreStore _store;
        private readonly ICurrentUserContext _currentUserContext;
        private readonly UserAlertPreferenceService _preferenceService;
        private readonly ILogger<AdminService> _logger;

        public AdminService(
            IFirestoreStore store,
            ICurrentUserContext currentUserContext,
            UserAlertPreferenceService preferenceService,
            ILogger<AdminService> logger)
        {
            _store = store;
            _currentUserContext = currentUserContext;
            _preferenceService = preferenceService;
            _logger = logger;
        }

        public async Task<IReadOnlyList<UserListItemDto>> GetUsersAsync(CancellationToken cancellationToken = default)
        {
            var users = (await _store.GetAllAsync<FirebaseUserRecord>(FirestoreCollections.Users, cancellationToken))
                .OrderBy(u => u.FullName)
                .ToList();

            return users.Select(user => new UserListItemDto
            {
                Id = user.Id,
                Name = user.FullName,
                Email = user.Email,
                IsAdmin = user.Roles.Contains("Admin"),
                CreatedAt = user.CreatedAtUtc,
            }).ToList();
        }

        public async Task<UserListItemDto> CreateUserAsync(CreateUserRequestDto request, CancellationToken cancellationToken = default)
        {
            var tenantId = _currentUserContext.TenantId;
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();

            var existing = await _store.QueryAsync<FirebaseUserRecord>(
                FirestoreCollections.Users,
                u => string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase),
                cancellationToken);
            if (existing.Count > 0)
            {
                throw new ArgumentException("Ya existe una cuenta registrada con este correo.");
            }

            var roles = new List<string> { "User" };
            if (request.IsAdmin)
            {
                roles.Add("Admin");
            }

            var now = DateTime.UtcNow;
            var user = new FirebaseUserRecord
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FullName = request.Name.Trim(),
                UserName = normalizedEmail,
                Email = normalizedEmail,
                PasswordHash = HashPassword(request.Password),
                Roles = roles,
                IsActive = true,
                CreatedAtUtc = now,
            };

            await _store.UpsertAsync(FirestoreCollections.Users, user.Id.ToString(), user, cancellationToken);
            await _preferenceService.EnsureDefaultPreferencesAsync(user.Id, tenantId, cancellationToken);

            return new UserListItemDto
            {
                Id = user.Id,
                Name = user.FullName,
                Email = user.Email,
                IsAdmin = request.IsAdmin,
                CreatedAt = user.CreatedAtUtc,
            };
        }

        public async Task UpdateUserAsync(Guid userId, UpdateUserRequestDto request, CancellationToken cancellationToken = default)
        {
            var user = await _store.GetByIdAsync<FirebaseUserRecord>(FirestoreCollections.Users, userId.ToString(), cancellationToken)
                ?? throw new ArgumentException("Usuario no encontrado.");

            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                user.FullName = request.Name.Trim();
            }

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                var normalizedEmail = request.Email.Trim().ToLowerInvariant();
                var existing = await _store.QueryAsync<FirebaseUserRecord>(
                    FirestoreCollections.Users,
                    u => string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase) && u.Id != user.Id,
                    cancellationToken);
                if (existing.Count > 0)
                {
                    throw new ArgumentException("Ya existe una cuenta registrada con este correo.");
                }

                user.Email = normalizedEmail;
                user.UserName = normalizedEmail;
            }

            if (request.IsAdmin.HasValue)
            {
                if (request.IsAdmin.Value && !user.Roles.Contains("Admin"))
                {
                    user.Roles.Add("Admin");
                }
                else if (!request.IsAdmin.Value)
                {
                    user.Roles.Remove("Admin");
                }
            }

            await _store.UpsertAsync(FirestoreCollections.Users, user.Id.ToString(), user, cancellationToken);
        }

        public async Task DeleteUserAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var user = await _store.GetByIdAsync<FirebaseUserRecord>(FirestoreCollections.Users, userId.ToString(), cancellationToken)
                ?? throw new ArgumentException("Usuario no encontrado.");

            if (user.Id == _currentUserContext.UserId)
            {
                throw new ArgumentException("No puedes eliminar tu propia cuenta.");
            }

            await _store.DeleteAsync(FirestoreCollections.Users, user.Id.ToString(), cancellationToken);
        }

        public async Task<TenantEmailConfigDto> GetEmailConfigAsync(CancellationToken cancellationToken = default)
        {
            var tenantId = _currentUserContext.TenantId;
            var settings = (await _store.QueryAsync<TenantSettings>(
                FirestoreCollections.TenantSettings,
                s => s.TenantId == tenantId,
                cancellationToken)).FirstOrDefault();

            if (settings is null)
            {
                return new TenantEmailConfigDto
                {
                    EmailEnabled = true,
                };
            }

            return new TenantEmailConfigDto
            {
                SmtpHost = settings.SmtpHost,
                SmtpPort = settings.SmtpPort,
                SmtpUsername = settings.SmtpUsername,
                SmtpPassword = settings.SmtpPassword,
                SenderEmail = settings.SenderEmail,
                SenderName = settings.SenderName,
                UseSsl = settings.UseSsl,
                EmailEnabled = settings.EmailEnabled,
                EmailProvider = string.IsNullOrWhiteSpace(settings.EmailProvider) ? "Smtp" : settings.EmailProvider,
                BrevoApiKey = settings.BrevoApiKey,
            };
        }

        public async Task UpdateEmailConfigAsync(TenantEmailConfigDto request, CancellationToken cancellationToken = default)
        {
            var tenantId = _currentUserContext.TenantId;
            _logger.LogInformation(
                "UpdateEmailConfigAsync: TenantId={TenantId}, Provider={Provider}, Enabled={Enabled}, SmtpHost={SmtpHost}",
                tenantId,
                request.EmailProvider,
                request.EmailEnabled,
                request.SmtpHost);

            var settings = (await _store.QueryAsync<TenantSettings>(
                FirestoreCollections.TenantSettings,
                s => s.TenantId == tenantId,
                cancellationToken)).FirstOrDefault();

            if (settings is null)
            {
                settings = new TenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CreatedAt = DateTime.UtcNow,
                };
            }

            settings.SmtpHost = request.SmtpHost.Trim();
            settings.SmtpPort = request.SmtpPort;
            settings.SmtpUsername = request.SmtpUsername.Trim();
            settings.SmtpPassword = request.SmtpPassword;
            settings.SenderEmail = request.SenderEmail.Trim();
            settings.SenderName = request.SenderName.Trim();
            settings.UseSsl = request.UseSsl;
            settings.EmailEnabled = request.EmailEnabled;
            settings.EmailProvider = string.IsNullOrWhiteSpace(request.EmailProvider) ? "Smtp" : request.EmailProvider;
            settings.BrevoApiKey = request.BrevoApiKey?.Trim() ?? string.Empty;
            settings.UpdatedAt = DateTime.UtcNow;

            await _store.UpsertAsync(FirestoreCollections.TenantSettings, settings.Id.ToString(), settings, cancellationToken);
        }

        private static string HashPassword(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
        }
    }
}
