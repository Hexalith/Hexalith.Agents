namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>An adapter-local projection of the trusted prepared and admitted attempt, not a public contract.</summary>
/// <param name="AttemptId">The immutable logical attempt identity.</param>
/// <param name="Scope">The tenant and vendor submission scope.</param>
/// <param name="Route">The exact authorized route, versions and limits.</param>
/// <param name="InForceDataHandlingVersion">The accepted Agents handling version in force on this attempt.</param>
/// <param name="GraceExpiresAt">The exclusive expiry of a trusted tightening grace when the in-force version is older.</param>
/// <param name="Policy">The pinned vendor policy evidence expected on the receipt.</param>
/// <param name="AdmissionId">The original authorized admission identity.</param>
/// <param name="AdmissionFence">The original admission fence.</param>
/// <param name="MeasuredInputTokens">The exact authorized input measurement.</param>
/// <param name="MaxOutputTokens">The exact authorized output reservation.</param>
/// <param name="PreparedFingerprint">The original public prepared-attempt digest, preserved for the authority.</param>
/// <param name="DigestKeyVersion">The authorized tenant digest-key version.</param>
/// <param name="WireFingerprint">The separately bound tenant HMAC-SHA-256 of the canonical HTTP body.</param>
/// <param name="PreparedAt">The inclusive lower bound for evidence of the original dispatch.</param>
/// <param name="DispatchExpiresAt">The exclusive expiry of first-dispatch authority.</param>
internal sealed record InferenceBureauPreparedAttempt(
    string AttemptId,
    InferenceBureauTenantScope Scope,
    InferenceBureauRoute Route,
    ulong InForceDataHandlingVersion,
    DateTimeOffset? GraceExpiresAt,
    InferenceBureauPolicyPin Policy,
    string AdmissionId,
    ulong AdmissionFence,
    int MeasuredInputTokens,
    int MaxOutputTokens,
    string PreparedFingerprint,
    ulong DigestKeyVersion,
    string WireFingerprint,
    DateTimeOffset PreparedAt,
    DateTimeOffset DispatchExpiresAt);
