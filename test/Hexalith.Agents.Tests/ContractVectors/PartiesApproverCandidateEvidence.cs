namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Represents one freshly resolved candidate observation returned for AD-8 policy or runtime evaluation
/// in Parties Story 13 Case 6.
/// </summary>
/// <param name="Outcome">The Parties resolution outcome (for example <c>"Resolved"</c> or <c>"Unavailable"</c>).</param>
/// <param name="ContractVersion">The Parties evidence contract version (must be <c>1</c>).</param>
/// <param name="TenantId">The tenant identifier bound to the evidence.</param>
/// <param name="PartyId">The Party identifier bound to the evidence.</param>
/// <param name="Classification">The Party classification (<c>"Human"</c> or <c>"Organization"</c>).</param>
/// <param name="IsActive">Whether the Party is currently active.</param>
/// <param name="IsRestricted">Whether the Party is restricted.</param>
/// <param name="IsErasingOrErased">Whether the Party is erasing or erased.</param>
/// <param name="AuthenticatedHumanActorId">The bound stable non-PII human actor ID when <c>Classification == "Human"</c>.</param>
internal sealed record PartiesApproverCandidateEvidence(
    string Outcome,
    int ContractVersion,
    string TenantId,
    string PartyId,
    string? Classification,
    bool IsActive,
    bool IsRestricted,
    bool IsErasingOrErased,
    string? AuthenticatedHumanActorId);
