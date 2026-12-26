using System;
using System.Threading;
using System.Threading.Tasks;

namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Fail-closed default <see cref="IProviderSecretReferenceObserver"/> installed when no qualified
/// <c>EXT-SECRETS-BASE-1</c> secret-observation adapter is composed. Returns
/// <see cref="ProviderSecretObservationOutcome.Unavailable"/> without executing any external seam (C3, AD-9, AD-14).
/// </summary>
public sealed class UnavailableProviderSecretReferenceObserver(TimeProvider? clock = null) : IProviderSecretReferenceObserver
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>Gets a shared default fail-closed instance backed by <see cref="TimeProvider.System"/>.</summary>
    public static UnavailableProviderSecretReferenceObserver Instance { get; } = new();

    /// <inheritdoc />
    public Task<ProviderSecretReferenceObservation> ObserveAsync(
        string providerId,
        string modelId,
        string configurationReferenceId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(ProviderSecretReferenceObservation.Unavailable(_clock.GetUtcNow()));
    }
}
