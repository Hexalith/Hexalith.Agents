namespace Hexalith.Agents.Server.Tests.InferenceBureau;

internal sealed class InferenceBureauFixtureClock(DateTimeOffset now) : TimeProvider
{
    internal DateTimeOffset Current { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Current;
}
