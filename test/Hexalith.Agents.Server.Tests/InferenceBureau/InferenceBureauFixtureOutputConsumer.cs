using Hexalith.Agents.Server.Ports.InferenceBureau;

using Shouldly;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

internal sealed class InferenceBureauFixtureOutputConsumer : IInferenceBureauOutputConsumer
{
    internal int Calls { get; private set; }

    public Task ConsumeAsync(string text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        text.ShouldBe("fixture-poison-output-or-error");
        Calls++;
        return Task.CompletedTask;
    }
}
