namespace Hexalith.Agents.Server.Tests;

using Hexalith.EventStore.Client.Projections;

/// <summary>
/// Swappable <see cref="IReadModelStore"/> and <see cref="IReadModelBatchStore"/> proxy for shared query-host fixtures.
/// </summary>
internal sealed class DelegatingReadModelStore : IReadModelStore, IReadModelBatchStore
{
    /// <summary>Gets or sets the active <see cref="FakeReadModelStore"/> for the current test.</summary>
    internal FakeReadModelStore Current { get; set; } = new();

    /// <inheritdoc />
    public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
        where TValue : class
        => Current.GetAsync<TValue>(storeName, key, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
        where TValue : class
        => Current.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc />
    public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag, CancellationToken cancellationToken = default)
        where TValue : class
        => Current.TrySaveAsync(storeName, key, value, etag, cancellationToken);

    /// <inheritdoc />
    public Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)
        => Current.ExecuteAsync(batch, cancellationToken);
}
