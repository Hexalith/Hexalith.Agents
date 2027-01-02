namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Virtual <see cref="TimeProvider"/> that immediately advances virtual time by each scheduled delay
/// and invokes the timer callback asynchronously so paced retry/observation tests remain deterministic and fast.
/// </summary>
internal sealed class AutoAdvancingTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly Lock _sync = new();
    private readonly List<TimeSpan> _delays = [];
    private long _elapsedTicks;

    /// <summary>Gets the total virtual time elapsed across scheduled delays.</summary>
    internal TimeSpan Elapsed => TimeSpan.FromTicks(Volatile.Read(ref _elapsedTicks));

    /// <summary>Gets the sequence of scheduled delay durations.</summary>
    internal IReadOnlyList<TimeSpan> Delays
    {
        get
        {
            lock (_sync)
            {
                return [.. _delays];
            }
        }
    }

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _start.AddTicks(Volatile.Read(ref _elapsedTicks));

    /// <inheritdoc />
    public override long GetTimestamp() => Volatile.Read(ref _elapsedTicks);

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new AutoAdvancingTimer(this, callback, state);
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            Schedule(timer, dueTime);
        }

        return timer;
    }

    /// <summary>Records the scheduled delay, advances virtual time, and dispatches the timer callback.</summary>
    /// <param name="timer">The timer being scheduled.</param>
    /// <param name="dueTime">The non-infinite delay duration.</param>
    internal void Schedule(AutoAdvancingTimer timer, TimeSpan dueTime)
    {
        TimeSpan effective = dueTime < TimeSpan.Zero ? TimeSpan.Zero : dueTime;
        lock (_sync)
        {
            _delays.Add(effective);
            _elapsedTicks += effective.Ticks;
        }

        _ = ThreadPool.UnsafeQueueUserWorkItem(static item => item.Fire(), timer, preferLocal: true);
    }
}
