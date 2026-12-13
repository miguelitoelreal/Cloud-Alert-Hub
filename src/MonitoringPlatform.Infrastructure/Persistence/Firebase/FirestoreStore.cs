using System.Collections.Concurrent;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MonitoringPlatform.Infrastructure.Persistence.Firebase;

/// <summary>
/// Cloud Firestore-backed document store using Google.Cloud.Firestore.
/// Falls back to an in-memory store when Firebase:ProjectId is not configured so local builds/tests can run.
/// </summary>
public sealed class FirestoreStore : IFirestoreStore
{
    private readonly FirestoreDb? _db;
    private readonly ILogger<FirestoreStore> _logger;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, Dictionary<string, object?>>> _fallback = new();

    public bool IsFirestoreConnected => _db is not null;

    public FirestoreStore(IOptions<FirebaseOptions> options, ILogger<FirestoreStore> logger)
    {
        _logger = logger;
        var cfg = options.Value;

        var projectId = !string.IsNullOrWhiteSpace(cfg.ProjectId)
            ? cfg.ProjectId
            : Environment.GetEnvironmentVariable("GOOGLE_CLOUD_PROJECT")
              ?? Environment.GetEnvironmentVariable("FIREBASE_PROJECT_ID")
              ?? string.Empty;

        if (cfg.UseEmulator && !string.IsNullOrWhiteSpace(cfg.EmulatorHost))
        {
            Environment.SetEnvironmentVariable("FIRESTORE_EMULATOR_HOST", cfg.EmulatorHost);
            if (string.IsNullOrWhiteSpace(projectId))
            {
                projectId = "demo-cloud-alert-hub";
            }
        }

        if (string.IsNullOrWhiteSpace(projectId))
        {
            _logger.LogWarning(
                "Firebase:ProjectId is not configured. FirestoreStore is running in volatile in-memory fallback mode.");
            return;
        }

        var resolvedCredentialsPath = ResolveCredentialsPath(cfg.CredentialsPath);

        try
        {
            if (resolvedCredentialsPath is not null)
            {
                Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", resolvedCredentialsPath);
            }

            if (FirebaseApp.DefaultInstance is null)
            {
                var appOptions = new AppOptions { ProjectId = projectId };
                if (resolvedCredentialsPath is not null)
                {
                    appOptions.Credential = GoogleCredential.FromFile(resolvedCredentialsPath);
                }

                FirebaseApp.Create(appOptions);
            }

            _db = new FirestoreDbBuilder
            {
                ProjectId = projectId,
                EmulatorDetection = Google.Api.Gax.EmulatorDetection.EmulatorOrProduction,
            }.Build();

            _logger.LogInformation("Connected to Cloud Firestore project {ProjectId}.", projectId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Could not initialize Cloud Firestore for project {ProjectId}. Falling back to in-memory store.",
                projectId);
        }
    }

    public async Task<T?> GetByIdAsync<T>(string collection, string id, CancellationToken ct = default) where T : class
    {
        if (_db is null)
        {
            if (_fallback.TryGetValue(collection, out var col) && col.TryGetValue(id, out var data))
            {
                return FirestoreDocumentMapper.FromDictionary<T>(
                    data.ToDictionary(k => k.Key, k => k.Value!));
            }
            return null;
        }

        var snapshot = await _db.Collection(collection).Document(id).GetSnapshotAsync(ct);
        if (!snapshot.Exists)
        {
            return null;
        }

        return FirestoreDocumentMapper.FromDictionary<T>(snapshot.ToDictionary());
    }

    public async Task<IReadOnlyList<T>> GetAllAsync<T>(string collection, CancellationToken ct = default) where T : class
    {
        if (_db is null)
        {
            if (!_fallback.TryGetValue(collection, out var col))
            {
                return Array.Empty<T>();
            }

            return col.Values
                .Select(d => FirestoreDocumentMapper.FromDictionary<T>(
                    d.ToDictionary(k => k.Key, k => k.Value!)))
                .Where(x => x is not null)
                .Cast<T>()
                .ToList();
        }

        var snapshot = await _db.Collection(collection).GetSnapshotAsync(ct);
        return snapshot.Documents
            .Select(d => FirestoreDocumentMapper.FromDictionary<T>(d.ToDictionary()))
            .Where(x => x is not null)
            .Cast<T>()
            .ToList();
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string collection, Func<T, bool> predicate, CancellationToken ct = default) where T : class
    {
        var all = await GetAllAsync<T>(collection, ct);
        return all.Where(predicate).ToList();
    }

    public async Task UpsertAsync<T>(string collection, string id, T entity, CancellationToken ct = default) where T : class
    {
        var dict = FirestoreDocumentMapper.ToDictionary(entity);
        if (_db is null)
        {
            var col = _fallback.GetOrAdd(collection, _ => new ConcurrentDictionary<string, Dictionary<string, object?>>());
            col[id] = dict;
            return;
        }

        await _db.Collection(collection).Document(id).SetAsync(dict, cancellationToken: ct);
    }

    public async Task UpsertBatchAsync<T>(string collection, IEnumerable<(string Id, T Entity)> items, CancellationToken ct = default) where T : class
    {
        var list = items.ToList();
        if (list.Count == 0)
        {
            return;
        }

        if (_db is null)
        {
            var col = _fallback.GetOrAdd(collection, _ => new ConcurrentDictionary<string, Dictionary<string, object?>>());
            foreach (var (id, entity) in list)
            {
                col[id] = FirestoreDocumentMapper.ToDictionary(entity);
            }
            return;
        }

        // Firestore batches support up to 500 writes per commit.
        foreach (var chunk in list.Chunk(450))
        {
            var batch = _db.StartBatch();
            foreach (var (id, entity) in chunk)
            {
                var docRef = _db.Collection(collection).Document(id);
                batch.Set(docRef, FirestoreDocumentMapper.ToDictionary(entity));
            }
            await batch.CommitAsync(ct);
        }
    }

    public async Task DeleteAsync(string collection, string id, CancellationToken ct = default)
    {
        if (_db is null)
        {
            if (_fallback.TryGetValue(collection, out var col))
            {
                col.TryRemove(id, out _);
            }
            return;
        }

        await _db.Collection(collection).Document(id).DeleteAsync(cancellationToken: ct);
    }

    private static string? ResolveCredentialsPath(string? configuredPath)
    {
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return null;
        }

        if (File.Exists(configuredPath))
        {
            return Path.GetFullPath(configuredPath);
        }

        var fromBase = Path.Combine(AppContext.BaseDirectory, configuredPath);
        if (File.Exists(fromBase))
        {
            return fromBase;
        }

        var fromApiProject = Path.Combine(Directory.GetCurrentDirectory(), "src", "MonitoringPlatform.API", configuredPath);
        if (File.Exists(fromApiProject))
        {
            return fromApiProject;
        }

        return null;
    }
}
