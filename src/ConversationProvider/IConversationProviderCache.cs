namespace MultiMessengerAnalytics.ConversationProvider;

public interface IConversationProviderCache
{
    Task<byte[]?> GetAuth(string key);
    Task SetAuth(string key, byte[] bytes);

    /// <summary>WTelegramClient flushes the session on worker threads, where blocking on a Task is unsafe.</summary>
    void SetAuthSync(string key, byte[] bytes);

    /// <summary>What a provider keeps besides its sign-in; encrypted and deleted with the session like the sign-in,
    /// but never cleared as a cache.</summary>
    /// <returns><see langword="null"/> only for a row that is not there: one that cannot be read throws.</returns>
    Task<byte[]?> GetData(string key, CancellationToken cancellationToken = default);

    /// <summary>All or nothing: the rows are stored together, each added or overwritten.</summary>
    /// <returns><see langword="false"/> when they were not stored.</returns>
    Task<bool> SetData(IReadOnlyList<(string Key, byte[] Bytes)> rows, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetDataKeys(string keyPrefix, CancellationToken cancellationToken = default);

    /// <summary>An empty prefix deletes nothing.</summary>
    Task DeleteData(string keyPrefix, CancellationToken cancellationToken = default);
}
