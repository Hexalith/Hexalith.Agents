using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Versioned Provider explanations. Tenant results mask platform-only details.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<ProviderReadinessReasonCode>))]
public enum ProviderReadinessReasonCode
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>All checks passed.</summary>
    None = 1,

    /// <summary>The only warning compatible with callability.</summary>
    NonBlockingOperationalWarning = 2,

    /// <summary>A required dependency is unavailable.</summary>
    DependencyUnavailable = 3,

    /// <summary>The Agent’s selected entry is absent.</summary>
    EntryMissing = 4,

    /// <summary>The readiness observation is no longer current.</summary>
    Stale = 5,

    /// <summary>The entry is disabled.</summary>
    Disabled = 6,

    /// <summary>Platform-only configuration failure.</summary>
    Unconfigured = 7,

    /// <summary>Platform-only pricing failure.</summary>
    Unpriced = 8,

    /// <summary>Platform-only limits failure.</summary>
    InvalidLimits = 9,

    /// <summary>Platform-only SecretUnavailable (register ordinal 10).</summary>
    PlatformAccessUnavailable = 10,

    /// <summary>The observed capability version regressed.</summary>
    CapabilityVersionRegressed = 11,

    /// <summary>Platform-only adapter failure.</summary>
    AdapterUnavailable = 12,

    /// <summary>Platform-only health failure.</summary>
    ProviderHealthFailed = 13,

    /// <summary>The server could not determine readiness.</summary>
    Indeterminate = 14,

    /// <summary>Pricing and budget currencies differ.</summary>
    CurrencyMismatch = 15,

    /// <summary>The current terms lack effective acceptance.</summary>
    DataHandlingAcceptanceLapsed = 16,

    /// <summary>A platform-owned check failed.</summary>
    PlatformNotReady = 17,
}
