namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Server-internal classification of a provider secret-reference resolvability observation (<c>EXT-SECRETS-BASE-1</c>;
/// AD-9, AD-14). Never carries a secret value, vault URI, or raw secret-store error payload.
/// </summary>
public enum ProviderSecretObservationOutcome
{
    /// <summary>Absent or unrecognized outcome sentinel — always fails closed.</summary>
    Unknown = 0,

    /// <summary>No secret exists at the referenced opaque handle.</summary>
    Missing,

    /// <summary>Access to observe the referenced secret was denied by policy or authority checks.</summary>
    Denied,

    /// <summary>The opaque reference could not be resolved to a usable secret.</summary>
    Unresolved,

    /// <summary>The secret-observation seam is unavailable or unqualified.</summary>
    Unavailable,

    /// <summary>The opaque reference currently resolves to a usable secret without disclosing its value.</summary>
    Resolvable,
}
