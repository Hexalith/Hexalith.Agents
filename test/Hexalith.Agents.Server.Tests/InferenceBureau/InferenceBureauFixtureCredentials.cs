using Hexalith.Agents.Server.Ports.InferenceBureau;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

internal sealed class InferenceBureauFixtureCredentials(
    InferenceBureauPreparedAttempt expected,
    byte[] digestKey,
    bool wrongScope = false,
    bool wrongDigestVersion = false) : IInferenceBureauCredentialSource
{
    public Task<InferenceBureauCredential?> ResolveAsync(
        InferenceBureauPreparedAttempt attempt, bool forDispatch, CancellationToken cancellationToken)
        => Task.FromResult<InferenceBureauCredential?>(new(
            wrongScope ? expected.Scope with { TeamId = "vendor-team-b" } : expected.Scope,
            expected.Policy,
            wrongScope ? "fixture-team-b" : "fixture-team-a",
            forDispatch ? (wrongDigestVersion ? 999U : expected.DigestKeyVersion) : null,
            forDispatch ? digestKey.ToArray() : null));
}
