using Hexalith.Agents.Server.Ports.InferenceBureau;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

internal sealed class InferenceBureauDelayedFixtureCredentials : IInferenceBureauCredentialSource
{
    internal TaskCompletionSource<InferenceBureauCredential?> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal bool Requested { get; private set; }

    public Task<InferenceBureauCredential?> ResolveAsync(
        InferenceBureauPreparedAttempt attempt, bool forDispatch, CancellationToken cancellationToken)
    {
        Requested = true;
        return Completion.Task;
    }
}
