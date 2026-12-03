using Hexalith.Agents.Contracts.AgentInteraction;

namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Server-internal result of reading the caller's access to the Source Conversation for the invocation gate
/// (Story 2.2; AC1, AC2, AC3; AD-6, AD-12). It carries a fail-closed <see cref="Outcome"/>, freshness and
/// transient scope evidence. It does not carry Conversation content, participant PII or stream names (AC3; AD-14).
/// </summary>
/// <remarks>
/// This is not a public contract — it is a Server-only port type (mirroring <c>AgentPartyValidationResult</c>). The
/// implementation wraps the public Conversations authorized read seam <c>IConversationClient.GetConversationAsync</c>
/// (caller participates with sufficient role AND conversation loaded fresh); <see cref="IsFresh"/> feeds the separate
/// <see cref="AgentInteractionGateCheck.DependencyFreshness"/> check. Story 2.3 wires the live read.
/// </remarks>
/// <param name="Outcome">The fail-closed conversation-access outcome (only <see cref="AgentInteractionGateOutcome.Satisfied"/> permits the call).</param>
/// <param name="IsFresh">Whether the consulted Conversation read is within its freshness threshold.</param>
public sealed record ConversationAccessReadResult(AgentInteractionGateOutcome Outcome, bool IsFresh)
{
    /// <summary>Gets the tenant verified by the authorized read. An omitted tenant cannot authorize access.</summary>
    public string? SourceTenantId { get; init; }

    /// <summary>Gets the exact Conversation whose access was verified.</summary>
    public string? SourceConversationId { get; init; }

    /// <summary>Gets the exact Party for which access was verified.</summary>
    public string? AuthorizedPartyId { get; init; }

    /// <summary>Gets the fail-closed not-available result (the deferred default) — unavailable and not fresh.</summary>
    public static ConversationAccessReadResult Unavailable { get; } = new(AgentInteractionGateOutcome.Unavailable, false);
}
