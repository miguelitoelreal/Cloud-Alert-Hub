namespace MonitoringPlatform.Infrastructure.Persistence.Firebase;

/// <summary>
/// User profile document stored in Firestore (linked to Firebase Auth UID when available).
/// </summary>
public sealed class FirebaseUserRecord
{
    public Guid Id { get; set; }
    public string? FirebaseUid { get; set; }
    public string Email { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public Guid TenantId { get; set; }
    public List<string> Roles { get; set; } = new() { "User" };
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAtUtc { get; set; }
}

/// <summary>
/// Refresh token document stored in Firestore.
/// </summary>
public sealed class RefreshTokenRecord
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    public bool IsActive => RevokedAtUtc is null && DateTime.UtcNow < ExpiresAtUtc;
}
