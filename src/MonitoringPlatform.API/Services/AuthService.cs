using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FirebaseAdmin;
using FirebaseAdmin.Auth;
using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Services
{
    public class AuthService
    {
        private const string DefaultRole = "User";

        private readonly IFirestoreStore _store;
        private readonly JwtTokenService _jwtTokenService;
        private readonly UserAlertPreferenceService _preferenceService;

        public AuthService(
            IFirestoreStore store,
            JwtTokenService jwtTokenService,
            UserAlertPreferenceService preferenceService)
        {
            _store = store;
            _jwtTokenService = jwtTokenService;
            _preferenceService = preferenceService;
        }

        public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var existingUsers = await _store.QueryAsync<FirebaseUserRecord>(
                FirestoreCollections.Users,
                u => string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase),
                cancellationToken);

            if (existingUsers.Count > 0)
            {
                throw new ArgumentException("Ya existe una cuenta registrada con este correo.");
            }

            var now = DateTime.UtcNow;
            var allUsers = await _store.GetAllAsync<FirebaseUserRecord>(FirestoreCollections.Users, cancellationToken);
            var isFirstUserEver = allUsers.Count == 0;

            var tenantName = $"{request.Name.Trim()} Workspace";
            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = tenantName,
                Slug = await CreateUniqueTenantSlugAsync(tenantName, cancellationToken),
                CreatedAtUtc = now,
            };
            await _store.UpsertAsync(FirestoreCollections.Tenants, tenant.Id.ToString(), tenant, cancellationToken);

            var tenantSettings = new TenantSettings
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Id,
                EmailEnabled = true,
                SmtpHost = "",
                SmtpPort = 587,
                SmtpUsername = "",
                SmtpPassword = "",
                SenderEmail = "",
                SenderName = "Cloud Alert Hub",
                UseSsl = true,
                CreatedAt = now,
                UpdatedAt = now,
            };
            await _store.UpsertAsync(FirestoreCollections.TenantSettings, tenantSettings.Id.ToString(), tenantSettings, cancellationToken);

            var roles = new List<string> { DefaultRole };
            if (isFirstUserEver)
            {
                roles.Add("Admin");
            }

            string? firebaseUid = null;
            if (FirebaseApp.DefaultInstance is not null)
            {
                try
                {
                    var fbUser = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
                    {
                        Email = normalizedEmail,
                        Password = request.Password,
                        DisplayName = request.Name.Trim(),
                        EmailVerified = true,
                    }, cancellationToken);
                    firebaseUid = fbUser.Uid;
                }
                catch
                {
                    // Firebase Auth creation is best-effort if project auth isn't enabled yet.
                }
            }

            var user = new FirebaseUserRecord
            {
                Id = Guid.NewGuid(),
                FirebaseUid = firebaseUid,
                TenantId = tenant.Id,
                FullName = request.Name.Trim(),
                UserName = normalizedEmail,
                Email = normalizedEmail,
                PasswordHash = HashPassword(request.Password),
                Roles = roles,
                IsActive = true,
                CreatedAtUtc = now,
            };

            await _store.UpsertAsync(FirestoreCollections.Users, user.Id.ToString(), user, cancellationToken);
            await _preferenceService.EnsureDefaultPreferencesAsync(user.Id, tenant.Id, cancellationToken);

            return await CreateAuthResponseAsync(user, tenant, cancellationToken);
        }

        public async Task<AuthResponseDto> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            var users = await _store.QueryAsync<FirebaseUserRecord>(
                FirestoreCollections.Users,
                u => string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase),
                cancellationToken);

            var user = users.FirstOrDefault();
            if (user is null || string.IsNullOrWhiteSpace(user.PasswordHash) || !VerifyPassword(request.Password, user.PasswordHash))
            {
                throw new UnauthorizedAccessException("Correo o contraseña incorrectos.");
            }

            user.LastLoginAtUtc = DateTime.UtcNow;
            await _store.UpsertAsync(FirestoreCollections.Users, user.Id.ToString(), user, cancellationToken);

            var tenant = await GetOrFallbackTenantAsync(user.TenantId, cancellationToken);
            return await CreateAuthResponseAsync(user, tenant, cancellationToken);
        }

        public async Task<AuthResponseDto> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
        {
            var tokenHash = JwtTokenService.ComputeHash(refreshToken.Trim());
            var matches = await _store.QueryAsync<RefreshTokenRecord>(
                FirestoreCollections.RefreshTokens,
                t => t.TokenHash == tokenHash,
                cancellationToken);

            var persistedRefreshToken = matches.FirstOrDefault();
            if (persistedRefreshToken is null || !persistedRefreshToken.IsActive)
            {
                throw new UnauthorizedAccessException("La sesión ya no es válida. Inicia sesión nuevamente.");
            }

            persistedRefreshToken.RevokedAtUtc = DateTime.UtcNow;
            var replacement = _jwtTokenService.GenerateRefreshToken();
            persistedRefreshToken.ReplacedByTokenHash = replacement.TokenHash;
            await _store.UpsertAsync(FirestoreCollections.RefreshTokens, persistedRefreshToken.Id.ToString(), persistedRefreshToken, cancellationToken);

            var user = await _store.GetByIdAsync<FirebaseUserRecord>(FirestoreCollections.Users, persistedRefreshToken.UserId.ToString(), cancellationToken)
                ?? throw new UnauthorizedAccessException("Usuario no encontrado.");

            var newToken = new RefreshTokenRecord
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = replacement.TokenHash,
                ExpiresAtUtc = replacement.ExpiresAt,
                CreatedAtUtc = DateTime.UtcNow,
            };
            await _store.UpsertAsync(FirestoreCollections.RefreshTokens, newToken.Id.ToString(), newToken, cancellationToken);

            var tenant = await GetOrFallbackTenantAsync(user.TenantId, cancellationToken);
            var roles = user.Roles.ToArray();
            var accessToken = _jwtTokenService.GenerateAccessToken(user, tenant.Slug, roles);

            return new AuthResponseDto
            {
                AccessToken = accessToken.Token,
                RefreshToken = replacement.Token,
                AccessTokenExpiresAt = accessToken.ExpiresAt,
                User = MapUser(user, tenant, roles),
            };
        }

        public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken)
        {
            var activeTokens = await _store.QueryAsync<RefreshTokenRecord>(
                FirestoreCollections.RefreshTokens,
                x => x.UserId == userId && x.RevokedAtUtc == null,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                var hash = JwtTokenService.ComputeHash(refreshToken.Trim());
                activeTokens = activeTokens.Where(x => x.TokenHash == hash).ToList();
            }

            if (activeTokens.Count == 0)
            {
                return;
            }

            var revokedAt = DateTime.UtcNow;
            foreach (var token in activeTokens)
            {
                token.RevokedAtUtc = revokedAt;
                await _store.UpsertAsync(FirestoreCollections.RefreshTokens, token.Id.ToString(), token, cancellationToken);
            }
        }

        public async Task<AuthUserDto?> GetCurrentUserAsync(Guid userId)
        {
            var user = await _store.GetByIdAsync<FirebaseUserRecord>(FirestoreCollections.Users, userId.ToString());
            if (user is null)
            {
                return null;
            }

            var tenant = await GetOrFallbackTenantAsync(user.TenantId, CancellationToken.None);
            return MapUser(user, tenant, user.Roles.ToArray());
        }

        public async Task<AuthUserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequestDto request, CancellationToken cancellationToken)
        {
            var user = await _store.GetByIdAsync<FirebaseUserRecord>(FirestoreCollections.Users, userId.ToString(), cancellationToken)
                ?? throw new ArgumentException("Usuario no encontrado.");

            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
            {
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

            user.FullName = request.Name.Trim();
            await _store.UpsertAsync(FirestoreCollections.Users, user.Id.ToString(), user, cancellationToken);

            var tenant = await GetOrFallbackTenantAsync(user.TenantId, cancellationToken);
            return MapUser(user, tenant, user.Roles.ToArray());
        }

        public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken cancellationToken)
        {
            var user = await _store.GetByIdAsync<FirebaseUserRecord>(FirestoreCollections.Users, userId.ToString(), cancellationToken)
                ?? throw new ArgumentException("Usuario no encontrado.");

            if (string.IsNullOrWhiteSpace(user.PasswordHash) || !VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                throw new ArgumentException("La contraseña actual es incorrecta.");
            }

            user.PasswordHash = HashPassword(request.NewPassword);
            await _store.UpsertAsync(FirestoreCollections.Users, user.Id.ToString(), user, cancellationToken);
        }

        private async Task<AuthResponseDto> CreateAuthResponseAsync(FirebaseUserRecord user, Tenant tenant, CancellationToken cancellationToken)
        {
            var roles = user.Roles.ToArray();
            var accessToken = _jwtTokenService.GenerateAccessToken(user, tenant.Slug, roles);
            var refreshToken = _jwtTokenService.GenerateRefreshToken();

            var tokenRecord = new RefreshTokenRecord
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = refreshToken.TokenHash,
                ExpiresAtUtc = refreshToken.ExpiresAt,
                CreatedAtUtc = DateTime.UtcNow,
            };

            await _store.UpsertAsync(FirestoreCollections.RefreshTokens, tokenRecord.Id.ToString(), tokenRecord, cancellationToken);

            return new AuthResponseDto
            {
                AccessToken = accessToken.Token,
                RefreshToken = refreshToken.Token,
                AccessTokenExpiresAt = accessToken.ExpiresAt,
                User = MapUser(user, tenant, roles),
            };
        }

        private async Task<Tenant> GetOrFallbackTenantAsync(Guid tenantId, CancellationToken cancellationToken)
        {
            return await _store.GetByIdAsync<Tenant>(FirestoreCollections.Tenants, tenantId.ToString(), cancellationToken)
                ?? new Tenant { Id = tenantId, Name = "Workspace", Slug = "workspace" };
        }

        private async Task<string> CreateUniqueTenantSlugAsync(string value, CancellationToken cancellationToken)
        {
            var baseSlug = Regex.Replace(value.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (string.IsNullOrWhiteSpace(baseSlug))
            {
                baseSlug = "workspace";
            }

            var tenants = await _store.GetAllAsync<Tenant>(FirestoreCollections.Tenants, cancellationToken);
            var existingSlugs = tenants.Select(t => t.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var slug = baseSlug;
            var suffix = 2;
            while (existingSlugs.Contains(slug))
            {
                slug = $"{baseSlug}-{suffix}";
                suffix++;
            }

            return slug;
        }

        private static AuthUserDto MapUser(FirebaseUserRecord user, Tenant tenant, IReadOnlyList<string> roles)
        {
            return new AuthUserDto
            {
                Id = user.Id,
                Name = user.FullName,
                Email = user.Email,
                CreatedAt = user.CreatedAtUtc,
                TenantId = user.TenantId,
                TenantSlug = tenant.Slug,
                TenantName = tenant.Name,
                Roles = roles,
            };
        }

        private static string HashPassword(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
        }

        private static bool VerifyPassword(string password, string storedHash)
        {
            var parts = storedHash.Split(':');
            if (parts.Length != 2)
            {
                return false;
            }

            var salt = Convert.FromBase64String(parts[0]);
            var expectedHash = Convert.FromBase64String(parts[1]);
            var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
    }
}
