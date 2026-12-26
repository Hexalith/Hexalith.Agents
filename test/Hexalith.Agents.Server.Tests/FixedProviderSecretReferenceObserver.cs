using System;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Server.Ports;

namespace Hexalith.Agents.Server.Tests;

/// <summary>Deterministic test double for <see cref="IProviderSecretReferenceObserver"/>.</summary>
internal sealed class FixedProviderSecretReferenceObserver(ProviderSecretReferenceObservation observation)
    : IProviderSecretReferenceObserver
{
    internal static readonly DateTimeOffset DefaultObservedAt = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    public int CallCount { get; private set; }

    public static FixedProviderSecretReferenceObserver Resolvable(DateTimeOffset? observedAt = null)
        => new(ProviderSecretReferenceObservation.Resolvable(observedAt ?? DefaultObservedAt));

    public static FixedProviderSecretReferenceObserver WithOutcome(
        ProviderSecretObservationOutcome outcome,
        DateTimeOffset? observedAt = null)
        => new(new ProviderSecretReferenceObservation(outcome, observedAt ?? DefaultObservedAt));

    public Task<ProviderSecretReferenceObservation> ObserveAsync(
        string providerId,
        string modelId,
        string configurationReferenceId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CallCount++;
        return Task.FromResult(observation);
    }
}
