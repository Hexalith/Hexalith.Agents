namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>A trusted, in-process transient output handoff used only for the fresh completion response.</summary>
internal interface IInferenceBureauOutputConsumer
{
    /// <summary>Consumes verified fresh output without logging or retaining an unprotected copy.</summary>
    /// <param name="text">Confidential generated text.</param>
    /// <param name="cancellationToken">The original dispatch deadline and caller cancellation.</param>
    /// <returns>Completion of the transient handoff.</returns>
    Task ConsumeAsync(string text, CancellationToken cancellationToken);
}
