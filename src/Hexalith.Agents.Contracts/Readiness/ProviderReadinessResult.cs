using System.Text.Json.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>
/// Tenant-safe observation of the Agent's selected Provider. The producer owns authority checks and
/// the original grace deadline. The contract checks consistency at the supplied evaluation instant.
/// </summary>
/// <remarks>Untrusted JSON must be read with <see cref="ReadinessJson.ReadProvider"/> to reject duplicate fields.</remarks>
public sealed class ProviderReadinessResult
{
    /// <summary>Validates the server triple and masks platform-only faults before exposing any properties.</summary>
    public ProviderReadinessResult(
        ProviderOperationalState operationalState,
        ReadinessCallability callability,
        ProviderReadinessReasonCode reasonCode,
        ulong capabilityVersion,
        ulong currentDataHandlingVersion,
        ulong inForceDataHandlingVersion,
        DateTimeOffset? graceExpiresAt,
        DateTimeOffset observedAt,
        DateTimeOffset validUntil,
        ReadinessFreshness freshness)
    {
        ArgumentNullException.ThrowIfNull(freshness);
        ReadinessFreshness.RequireUtc(observedAt, nameof(observedAt));
        ReadinessFreshness.RequireUtc(validUntil, nameof(validUntil));
        if (freshness.Basis != FreshnessBasis.ValidityWindow || freshness.ValidUntil != validUntil)
        {
            throw new ArgumentException("Provider expiry must match the freshness window.", nameof(freshness));
        }

        bool validTriple = (operationalState, callability, reasonCode) switch
        {
            (ProviderOperationalState.Ready, ReadinessCallability.Callable, ProviderReadinessReasonCode.None) => true,
            (ProviderOperationalState.Degraded, ReadinessCallability.Callable, ProviderReadinessReasonCode.NonBlockingOperationalWarning) => true,
            (ProviderOperationalState.Blocked, ReadinessCallability.Blocked, >= ProviderReadinessReasonCode.DependencyUnavailable)
                => Enum.IsDefined(reasonCode),
            _ => false,
        };
        if (!validTriple)
        {
            throw new ArgumentException("Invalid Provider readiness triple.", nameof(reasonCode));
        }

        if (inForceDataHandlingVersion > currentDataHandlingVersion
            || (callability == ReadinessCallability.Callable && (capabilityVersion == 0 || currentDataHandlingVersion == 0))
            || (reasonCode == ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed
                && currentDataHandlingVersion > 0 && currentDataHandlingVersion == inForceDataHandlingVersion))
        {
            throw new ArgumentException("Invalid Provider versions.", nameof(currentDataHandlingVersion));
        }

        DateTimeOffset evaluation = freshness.EvaluatedAt;
        if (graceExpiresAt is { } grace)
        {
            ReadinessFreshness.RequireUtc(grace, nameof(graceExpiresAt));
            if (inForceDataHandlingVersion == 0 || inForceDataHandlingVersion == currentDataHandlingVersion
                || (reasonCode == ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed && grace > evaluation)
                || grace - evaluation > TimeSpan.FromDays(30) || grace - observedAt > TimeSpan.FromDays(30))
            {
                throw new ArgumentException("Grace requires a prior accepted version and a valid deadline.", nameof(graceExpiresAt));
            }

            if (grace <= evaluation)
            {
                graceExpiresAt = null;
            }
        }

        if (observedAt > evaluation || evaluation >= validUntil)
        {
            reasonCode = ProviderReadinessReasonCode.Stale;
            operationalState = ProviderOperationalState.Blocked;
            callability = ReadinessCallability.Blocked;
        }
        else if (callability == ReadinessCallability.Callable && inForceDataHandlingVersion != currentDataHandlingVersion && graceExpiresAt is null)
        {
            reasonCode = ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed;
            operationalState = ProviderOperationalState.Blocked;
            callability = ReadinessCallability.Blocked;
        }
        else if (callability == ReadinessCallability.Callable && validUntil > graceExpiresAt)
        {
            throw new ArgumentException("Provider validity cannot extend beyond the grace deadline.", nameof(validUntil));
        }

        OperationalState = operationalState;
        Callability = callability;
        ReasonCode = reasonCode switch
        {
            ProviderReadinessReasonCode.Unconfigured or ProviderReadinessReasonCode.Unpriced
                or ProviderReadinessReasonCode.InvalidLimits or ProviderReadinessReasonCode.PlatformAccessUnavailable
                or ProviderReadinessReasonCode.AdapterUnavailable or ProviderReadinessReasonCode.ProviderHealthFailed
                => ProviderReadinessReasonCode.PlatformNotReady,
            _ => reasonCode,
        };
        CapabilityVersion = capabilityVersion;
        CurrentDataHandlingVersion = currentDataHandlingVersion;
        InForceDataHandlingVersion = inForceDataHandlingVersion;
        GraceExpiresAt = graceExpiresAt;
        ObservedAt = observedAt;
        ValidUntil = validUntil;
        Freshness = freshness;
    }

    /// <summary>Gets the operational state, retaining a callable warning.</summary>
    public ProviderOperationalState OperationalState { get; }

    /// <summary>Gets the explicit Provider verdict.</summary>
    public ReadinessCallability Callability { get; }

    /// <summary>Gets the tenant-safe explanation.</summary>
    [JsonConverter(typeof(TenantProviderReasonConverter))]
    public ProviderReadinessReasonCode ReasonCode { get; }

    /// <summary>Gets the entry-scoped capability version.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ulong CapabilityVersion { get; private init; }

    /// <summary>Gets the catalog terms version.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ulong CurrentDataHandlingVersion { get; private init; }

    /// <summary>Gets the effective terms version, or zero when none is accepted.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public ulong InForceDataHandlingVersion { get; private init; }

    /// <summary>Gets the exclusive deadline during an unexpired tightening grace.</summary>
    public DateTimeOffset? GraceExpiresAt { get; }

    /// <summary>Gets the UTC observation instant.</summary>
    public DateTimeOffset ObservedAt { get; }

    /// <summary>Gets the exclusive UTC expiry.</summary>
    public DateTimeOffset ValidUntil { get; }

    /// <summary>Gets the original server freshness value.</summary>
    public ReadinessFreshness Freshness { get; }
}
