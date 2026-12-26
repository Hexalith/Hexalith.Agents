using System;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.Server.Ports;

namespace Hexalith.Agents.Server.Application.Agents;

/// <summary>
/// Pure, deterministic mapping from a safe catalog read result to the trusted
/// <see cref="ProviderSelectionValidationStatus"/> verdict (Story 1.5; AC2, AC4; AD-9, AD-10, AD-12). Shared by the
/// selection orchestration and the activation re-validation step so both compute provider readiness identically.
/// </summary>
/// <remarks>
/// Precedence is top-to-bottom: existence → authorization → availability → enabled → text-gen → configured →
/// capability metadata → pricing → tenant terms eligibility → capability-version floor →
/// <see cref="ProviderSelectionValidationStatus.Valid"/>.
/// It reads only the safe projection and fails closed on any uncertainty (an unauthorized/unavailable/degraded
/// read never resolves to <c>Valid</c>).
/// </remarks>
internal static class ProviderSelectionVerdict
{
    /// <summary>Computes the fail-closed provider-readiness verdict from a catalog read result.</summary>
    /// <param name="result">The safe catalog read result.</param>
    /// <param name="expectedTenantId">The tenant scope the read must prove.</param>
    /// <param name="expectedProviderId">The provider identifier the returned entry must match.</param>
    /// <param name="expectedModelId">The model identifier the returned entry must match.</param>
    /// <returns>The deterministic verdict.</returns>
    internal static ProviderSelectionValidationStatus Evaluate(
        ProviderCatalogEntryReadResult? result,
        string expectedTenantId,
        string expectedProviderId,
        string expectedModelId)
        => result switch
        {
            // Authorization fails closed before anything else; a cross-tenant read surfaces as
            // NotAuthorized → Unauthorized and never leaks another tenant's records (AC4).
            { Status: ProviderCatalogInspectionStatus.NotAuthorized } => ProviderSelectionValidationStatus.Unauthorized,

            // Existence and entry verdicts require verified tenant, provider, and model provenance.
            // Missing or mismatched provenance fails closed as Unavailable rather than Missing or Valid.
            { Status: ProviderCatalogInspectionStatus.EntryNotFound }
                when result.MatchesNotFound(expectedTenantId, expectedProviderId, expectedModelId)
                => ProviderSelectionValidationStatus.Missing,

            // A successful read with a scope-verified entry is graded by capability; a missing, degraded, or
            // misrouted read fails closed to Unavailable (AD-12), as does any unexpected/future status.
            { Status: ProviderCatalogInspectionStatus.Success }
                when result.MatchesEntry(expectedTenantId, expectedProviderId, expectedModelId)
                => EvaluateEntry(result.Entry!),

            _ => ProviderSelectionValidationStatus.Unavailable,
        };

    /// <summary>
    /// Evaluates static catalog readiness and, only when every catalog gate passes, re-observes the opaque secret
    /// reference through <paramref name="secretObserver"/>. Absent or <see cref="ProviderSecretObservationOutcome.Missing"/>
    /// observations map to <see cref="ProviderSelectionValidationStatus.NotConfigured"/>; <c>Denied</c>,
    /// <c>Unresolved</c>, <c>Unavailable</c>, malformed/missing-timestamp observations, or non-cancellation observer
    /// faults map to <see cref="ProviderSelectionValidationStatus.Unavailable"/>.
    /// </summary>
    internal static async Task<(ProviderSelectionValidationStatus Verdict, bool AuthorityExpired)> EvaluateWithSecretObservationAsync(
        ProviderCatalogEntryReadResult? result,
        string expectedTenantId,
        string expectedProviderId,
        string expectedModelId,
        IProviderSecretReferenceObserver secretObserver,
        AgentAuthorityValidity? authority,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(secretObserver);
        ct.ThrowIfCancellationRequested();

        ProviderSelectionValidationStatus staticVerdict = Evaluate(
            result,
            expectedTenantId,
            expectedProviderId,
            expectedModelId);
        if (staticVerdict != ProviderSelectionValidationStatus.Valid)
        {
            return (staticVerdict, false);
        }

        ProviderCatalogEntryView entry = result!.Entry!;
        if (!ProviderCatalogAggregate.IsSafeConfigurationReference(entry.ConfigurationReferenceId))
        {
            return (ProviderSelectionValidationStatus.NotConfigured, false);
        }

        ProviderSecretReferenceObservation? observation;
        try
        {
            observation = await secretObserver
                .ObserveAsync(entry.ProviderId, entry.ModelId, entry.ConfigurationReferenceId!, ct)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            return authority?.IsCurrent == false
                ? (ProviderSelectionValidationStatus.Unavailable, true)
                : (ProviderSelectionValidationStatus.Unavailable, false);
        }

        ct.ThrowIfCancellationRequested();
        if (authority?.IsCurrent == false)
        {
            return (ProviderSelectionValidationStatus.Unavailable, true);
        }

        return (MapSecretObservation(observation), false);
    }

    internal static ProviderSelectionValidationStatus MapSecretObservation(ProviderSecretReferenceObservation? observation)
    {
        if (observation is null)
        {
            return ProviderSelectionValidationStatus.NotConfigured;
        }

        if (!observation.HasValidTimestamp)
        {
            return ProviderSelectionValidationStatus.Unavailable;
        }

        if (observation.Outcome == ProviderSecretObservationOutcome.Missing)
        {
            return ProviderSelectionValidationStatus.NotConfigured;
        }

        return observation.IsResolvable
            ? ProviderSelectionValidationStatus.Valid
            : ProviderSelectionValidationStatus.Unavailable;
    }

    private static ProviderSelectionValidationStatus EvaluateEntry(ProviderCatalogEntryView entry)
    {
        if (entry.Status != ProviderModelStatus.Enabled)
        {
            return ProviderSelectionValidationStatus.Disabled;
        }

        if (!entry.SupportsTextGeneration)
        {
            return ProviderSelectionValidationStatus.NotTextGenerationCapable;
        }

        if (entry.ConfigurationState != ProviderConfigurationState.Configured
            || string.IsNullOrWhiteSpace(entry.ConfigurationReferenceId))
        {
            return ProviderSelectionValidationStatus.NotConfigured;
        }

        if (!HasValidCapabilityMetadata(entry))
        {
            return ProviderSelectionValidationStatus.MissingCapabilityMetadata;
        }

        if (!HasValidPricing(entry.Pricing))
        {
            return ProviderSelectionValidationStatus.Unpriced;
        }

        // The tenant join owns terms eligibility. A platform-valid entry still blocks when its
        // tenant's accepted terms are absent, declined, expired, or awaiting a fresh projection.
        if (!entry.IsSelectableForNewActiveUse)
        {
            return ProviderSelectionValidationStatus.Unavailable;
        }

        return entry.CapabilityVersion >= 1
            ? ProviderSelectionValidationStatus.Valid
            : ProviderSelectionValidationStatus.Regressed;
    }

    // The AD-10 capability floor: positive, internally-consistent context/output limits and a valid timeout policy.
    private static bool HasValidCapabilityMetadata(ProviderCatalogEntryView entry)
        => entry.ContextWindowTokenLimit > 0
            && entry.MaxOutputTokenLimit > 0
            && entry.MaxOutputTokenLimit <= entry.ContextWindowTokenLimit
            && entry.TimeoutPolicy is { RequestTimeoutMilliseconds: > 0, MaxRetries: >= 0 };

    private static bool HasValidPricing(ProviderModelPricing? pricing)
        => pricing is { PricingVersion: >= 1, InputTokenUnitPrice: > 0, OutputTokenUnitPrice: > 0 }
            && Iso4217CurrencyCodes.IsValid(pricing.Currency);
}
