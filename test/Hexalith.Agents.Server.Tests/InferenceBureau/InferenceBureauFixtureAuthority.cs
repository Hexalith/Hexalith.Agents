using Hexalith.Agents.Server.Ports.InferenceBureau;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

internal sealed class InferenceBureauFixtureAuthority(InferenceBureauPreparedAttempt expected, Action? afterClaim = null) : IInferenceBureauAttemptAuthority
{
    private int _claimed;

    public Task<bool> TryClaimFirstDispatchAsync(
        string authenticatedTenantId, InferenceBureauPreparedAttempt attempt, CancellationToken cancellationToken)
    {
        bool claimed = !cancellationToken.IsCancellationRequested && authenticatedTenantId == expected.Scope.TenantId
            && attempt == expected && Interlocked.CompareExchange(ref _claimed, 1, 0) == 0;
        if (claimed)
        {
            afterClaim?.Invoke();
        }

        return Task.FromResult(claimed);
    }

    public Task<InferenceBureauPreparedAttempt?> ReadClaimedAttemptAsync(
        string authenticatedTenantId, string attemptId, CancellationToken cancellationToken)
        => Task.FromResult(!cancellationToken.IsCancellationRequested && authenticatedTenantId == expected.Scope.TenantId
            && attemptId == expected.AttemptId && Volatile.Read(ref _claimed) == 1 ? expected : null);
}
