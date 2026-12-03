namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>The owner-provisioned resolver for independently isolated tenant accounts.</summary>
internal interface IInferenceBureauCredentialSource
{
    /// <summary>
    /// Resolves a credential for the exact authorized scope using offline owner-provisioned evidence.
    /// This pre-claim resolver must not call any Provider endpoint, including configuration or readiness endpoints. For dispatch it must be the pinned submission key
    /// under the current effective Directives, with one upstream attempt, no fallback, no content logging, no
    /// mixed-model behavior, and only the pinned model and upstream Provider. For lookup it must be authorized
    /// to read the original account's receipts under the historical policy pin. Project keys are not a tenant boundary.
    /// </summary>
    /// <param name="attempt">The prepared descriptor with the expected scope and route.</param>
    /// <param name="forDispatch">Whether the credential will be used to submit, rather than only to read.</param>
    /// <param name="cancellationToken">The deadline and caller cancellation.</param>
    /// <returns>The verified credential, or null when any binding cannot be verified.</returns>
    Task<InferenceBureauCredential?> ResolveAsync(
        InferenceBureauPreparedAttempt attempt,
        bool forDispatch,
        CancellationToken cancellationToken);
}
