namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Timer handle returned by <see cref="AutoAdvancingTimeProvider"/>.
/// </summary>
internal sealed class AutoAdvancingTimer : ITimer
{
    private readonly AutoAdvancingTimeProvider _provider;
    private readonly TimerCallback _callback;
    private readonly object? _state;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="AutoAdvancingTimer"/> class.</summary>
    /// <param name="provider">The owning virtual time provider.</param>
    /// <param name="callback">The timer callback.</param>
    /// <param name="state">The callback state.</param>
    internal AutoAdvancingTimer(AutoAdvancingTimeProvider provider, TimerCallback callback, object? state)
    {
        _provider = provider;
        _callback = callback;
        _state = state;
    }

    /// <inheritdoc />
    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return false;
        }

        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            _provider.Schedule(this, dueTime);
        }

        return true;
    }

    /// <inheritdoc />
    public void Dispose() => Interlocked.Exchange(ref _disposed, 1);

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>Invokes the timer callback if the timer has not been disposed.</summary>
    internal void Fire()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            _callback(_state);
        }
    }
}
