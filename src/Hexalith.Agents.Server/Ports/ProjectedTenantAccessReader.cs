using Hexalith.Agents.Contracts.AgentInteraction;

namespace Hexalith.Agents.Server.Ports;

/// <summary>Authorizes only a contiguous fold that corresponds to the current authoritative source head.</summary>
public sealed class ProjectedTenantAccessReader(ICurrentTenantAuthoritySource source, IAgentDependencyAvailability availability,
    TimeProvider clock, ICurrentHumanActorSource? actorSource = null) : ITenantAccessReader
{
    /// <inheritdoc />
    public async Task<TenantAccessReadResult> ReadAsync(string tenantId, string actorUserId, string callerPartyId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if ((availability.Check("EXT-HOST-1") ?? availability.Check("EXT-PARTIES-1")
            ?? availability.Check("EXT-SECRETS-1")) is { } blocker)
        {
            return TenantAccessReadResult.Unavailable with { Dependency = blocker };
        }

        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(actorUserId))
        {
            return new(AgentInteractionGateOutcome.Unauthorized, false);
        }

        if (actorSource is null)
        {
            return TenantAccessReadResult.Unavailable;
        }

        bool administration = string.IsNullOrEmpty(callerPartyId);
        DateTimeOffset started = clock.GetUtcNow();
        CurrentHumanActorEvidence? actor;
        try
        {
            actor = await actorSource.ReadAsync(tenantId, actorUserId, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            ct.ThrowIfCancellationRequested();
            return TenantAccessReadResult.Unavailable;
        }

        ct.ThrowIfCancellationRequested();
        DateTimeOffset actorCompletedAt = clock.GetUtcNow();
        if (!IsCurrentActor(actor, tenantId, actorUserId, callerPartyId, administration, started, actorCompletedAt))
        {
            return new(AgentInteractionGateOutcome.Unauthorized, false);
        }

        bool ActorStillCurrent(DateTimeOffset now) => now >= actorCompletedAt
            && IsCurrentActor(actor, tenantId, actorUserId, callerPartyId, administration, started, now);

        try
        {
            TenantAuthorityEvidence? evidence = await source.ReadAsync(tenantId, false, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            DateTimeOffset now = clock.GetUtcNow();
            bool granted = ActorStillCurrent(now)
                && Grants(evidence, tenantId, actor.ActorId, administration ? "Agents.Administrator" : "User",
                    administration ? null : callerPartyId, false, now, started);
            return new(granted ? AgentInteractionGateOutcome.Satisfied : AgentInteractionGateOutcome.Unauthorized, granted)
            {
                Authority = granted ? new(clock, now, actor.ValidUntil < evidence!.ValidUntil ? actor.ValidUntil : evidence.ValidUntil) : null,
                CurrentActor = granted ? actor with { ValidUntil = actor.ValidUntil < evidence!.ValidUntil ? actor.ValidUntil : evidence.ValidUntil } : null,
            };
        }
        catch (Exception)
        {
            ct.ThrowIfCancellationRequested();
            return ActorStillCurrent(clock.GetUtcNow())
                ? TenantAccessReadResult.Unavailable
                : new(AgentInteractionGateOutcome.Unauthorized, false);
        }
    }

    private static bool IsCurrentActor([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] CurrentHumanActorEvidence? actor, string tenantId, string subject,
        string callerPartyId, bool administration, DateTimeOffset started, DateTimeOffset now)
        => actor?.IsCurrentFor(tenantId, subject, administration ? null : callerPartyId, started, now) == true;

    /// <summary>Checks complete source scope, event sequence, current tenant state and exact actor/role binding.</summary>
    internal static bool Grants(TenantAuthorityEvidence? evidence, string tenantId, string actorId, string role,
        string? partyId, bool global, DateTimeOffset now, DateTimeOffset? notBefore = null)
    {
        if (evidence is null || string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(actorId)
            || evidence.TenantId != tenantId
            || evidence.Domain != (global ? "global-administrators" : "tenants")
            || evidence.SourceTenantId != "system" || evidence.SourceAggregateId != (global ? "global-administrators" : tenantId)
            || evidence.Events is null || evidence.SourceHead <= 0 || evidence.Events.Count != evidence.SourceHead
            || now.Offset != TimeSpan.Zero
            || evidence.ObservedAt == default || evidence.ObservedAt > now || evidence.ValidUntil <= now
            || (notBefore is { } started && (started == default || started.Offset != TimeSpan.Zero || now < started || evidence.ObservedAt < started))
            || evidence.ObservedAt.Offset != TimeSpan.Zero || evidence.ValidUntil.Offset != TimeSpan.Zero)
        {
            return false;
        }

        bool active = global;
        bool granted = false;
        long position = 0;
        foreach (TenantAuthorityEvent item in evidence.Events)
        {
            // Every FR-33 role is valid source history; only an unknown role makes the fold uncertain.
            if (item is null || item.Sequence != ++position || item.Role is not ("TenantActive" or "User" or "Agents.Administrator"
                or "Agents.PlatformOperator" or "Agents.Approver" or "Agents.AuditOperator" or "Agents.Operator"))
            {
                return false;
            }

            if (item.Role == "TenantActive")
            {
                active = item.Granted;
            }
            else if (item.ActorId == actorId && item.Role == role)
            {
                // The actor's latest assignment decides; a revocation or a re-grant bound to another Party never
                // leaves an earlier binding granted.
                granted = item.Granted && item.PartyId == partyId;
            }
        }

        return position == evidence.SourceHead && active && granted;
    }
}
