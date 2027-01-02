namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Simple disposable callback scope used by shared test host fixtures to restore per-test stubs.
/// </summary>
/// <param name="onDispose">The cleanup callback invoked once on disposal.</param>
internal sealed class FixtureResetScope(Action onDispose) : IDisposable
{
    private Action? _onDispose = onDispose;

    /// <inheritdoc />
    public void Dispose() => Interlocked.Exchange(ref _onDispose, null)?.Invoke();
}
