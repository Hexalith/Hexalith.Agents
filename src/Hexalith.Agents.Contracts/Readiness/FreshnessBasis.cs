using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Discriminator for the AD-17 server observation.</summary>
[JsonConverter(typeof(UnknownFallbackEnumConverter<FreshnessBasis>))]
public enum FreshnessBasis
{
    /// <summary>Missing or unrecognized value.</summary>
    Unknown = 0,

    /// <summary>An observation with an exclusive expiry.</summary>
    ValidityWindow = 1,

    /// <summary>A projection observed relative to an optional accepted write.</summary>
    RevisionLag = 2,
}
