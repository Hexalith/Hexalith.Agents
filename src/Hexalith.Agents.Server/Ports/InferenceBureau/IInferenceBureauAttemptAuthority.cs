namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Independently owned authority for the prepared-attempt lifecycle. The adapter cannot mint grants.</summary>
internal interface IInferenceBureauAttemptAuthority
{
    /// <summary>
    /// Atomically claims the original first-dispatch grant for this exact descriptor, authenticated tenant and
    /// live admission. An expired, changed, or already claimed grant must refuse, including across restart.
    /// The caller treats loss of the claim acknowledgement as burned authority and never retries the claim.
    /// </summary>
    /// <param name="authenticatedTenantId">The trusted caller tenant, not a body field.</param>
    /// <param name="attempt">The exact proposed prepared descriptor.</param>
    /// <param name="cancellationToken">The deadline and caller cancellation.</param>
    /// <returns>Whether this caller safely won the single first-dispatch claim.</returns>
    Task<bool> TryClaimFirstDispatchAsync(
        string authenticatedTenantId,
        InferenceBureauPreparedAttempt attempt,
        CancellationToken cancellationToken);

    /// <summary>Reads the exact original claimed descriptor for an authenticated tenant and attempt, without renewing authority.</summary>
    /// <param name="authenticatedTenantId">The trusted caller tenant.</param>
    /// <param name="attemptId">The original attempt identity.</param>
    /// <param name="cancellationToken">The deadline and caller cancellation.</param>
    /// <returns>The authorized claimed descriptor, or null when absent, unauthorized or uncertain.</returns>
    Task<InferenceBureauPreparedAttempt?> ReadClaimedAttemptAsync(
        string authenticatedTenantId,
        string attemptId,
        CancellationToken cancellationToken);
}
