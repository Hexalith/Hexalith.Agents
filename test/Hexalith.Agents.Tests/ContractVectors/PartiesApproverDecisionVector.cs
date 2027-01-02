namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Represents one Parties Story 13 Case 6 AD-8 configuration or runtime action decision vector.
/// </summary>
/// <param name="Name">The exact Parties Story 13 Case 6 vector name.</param>
/// <param name="Action">The evaluated action (<c>"configure"</c> or one of the 9 runtime actions).</param>
/// <param name="Source">The policy source (<c>"predefined"</c>, <c>"role"</c>, or <c>"facilitator"</c>).</param>
/// <param name="Count">The number of nominated candidate Parties in the roster.</param>
/// <param name="Participant">Whether candidate index 0 is a current Conversation Participant.</param>
/// <param name="PeerParticipant">Whether candidate index 1 (peer) is a current Conversation Participant.</param>
/// <param name="Read">Whether the candidate holds current Conversation read access.</param>
/// <param name="Role">Whether the candidate holds the required tenant role.</param>
/// <param name="Facilitator">Whether the candidate holds <c>ParticipantRole.Facilitator</c>.</param>
/// <param name="Known">Whether the roster/authority observation is complete and unambiguous.</param>
/// <param name="Organization">Whether the targeted candidate resolves to an <c>Organization</c> Party.</param>
/// <param name="Unavailable">Whether the last candidate fails closed as <c>Unavailable</c>.</param>
/// <param name="Exclusion">The excluded actor role (<c>"caller"</c>, <c>"editor"</c>, <c>"requester"</c>, or <see langword="null"/>).</param>
/// <param name="Unrelated">Whether the excluded actor is the unrelated peer actor instead of the alias actor.</param>
public sealed record PartiesApproverDecisionVector(
    string Name,
    string Action,
    string Source,
    int Count,
    bool Participant,
    bool PeerParticipant,
    bool Read,
    bool Role,
    bool Facilitator,
    bool Known,
    bool Organization,
    bool Unavailable,
    string? Exclusion,
    bool Unrelated);
