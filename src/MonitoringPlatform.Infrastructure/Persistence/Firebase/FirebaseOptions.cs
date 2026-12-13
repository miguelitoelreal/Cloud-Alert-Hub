namespace MonitoringPlatform.Infrastructure.Persistence.Firebase;

/// <summary>
/// Configuration options for Firebase Admin SDK and Cloud Firestore.
/// </summary>
public sealed class FirebaseOptions
{
    public const string SectionName = "Firebase";

    public string ProjectId { get; set; } = string.Empty;
    public string CredentialsPath { get; set; } = string.Empty;
    public bool UseEmulator { get; set; }
    public string EmulatorHost { get; set; } = "127.0.0.1:8085";
}
