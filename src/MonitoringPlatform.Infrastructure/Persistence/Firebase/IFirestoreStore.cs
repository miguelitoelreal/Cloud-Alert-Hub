namespace MonitoringPlatform.Infrastructure.Persistence.Firebase;

/// <summary>
/// Abstraction over Cloud Firestore collections for repository and service implementations.
/// </summary>
public interface IFirestoreStore
{
    bool IsFirestoreConnected { get; }

    Task<T?> GetByIdAsync<T>(string collection, string id, CancellationToken ct = default) where T : class;
    Task<IReadOnlyList<T>> GetAllAsync<T>(string collection, CancellationToken ct = default) where T : class;
    Task<IReadOnlyList<T>> QueryAsync<T>(string collection, Func<T, bool> predicate, CancellationToken ct = default) where T : class;
    Task UpsertAsync<T>(string collection, string id, T entity, CancellationToken ct = default) where T : class;
    Task UpsertBatchAsync<T>(string collection, IEnumerable<(string Id, T Entity)> items, CancellationToken ct = default) where T : class;
    Task DeleteAsync(string collection, string id, CancellationToken ct = default);
}
