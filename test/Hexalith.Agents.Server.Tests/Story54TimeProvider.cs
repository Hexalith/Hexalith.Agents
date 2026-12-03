using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Server.Ports;

namespace Hexalith.Agents.Server.Tests;

/// <summary>A deterministic local evaluation clock, never production qualification evidence.</summary>
internal sealed class Story54TimeProvider : TimeProvider
{
    /// <summary>Gets or sets the local fixture instant.</summary>
    public DateTimeOffset Now { get; set; } = new(2026, 10, 14, 10, 0, 0, TimeSpan.Zero);
    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => Now;

    /// <summary>Creates a tenant grant with explicit current actor evidence and a matching transient bound.</summary>
    internal TenantAccessReadResult CreateTenantGrant(string tenantId, string subject, string actorId = "stable-actor")
        => new(AgentInteractionGateOutcome.Satisfied, IsFresh: true)
        {
            CurrentActor = new(tenantId, subject, actorId, "party-a", 1, 1, Now, Now.AddMinutes(1)),
            Authority = new(this, Now, Now.AddMinutes(1)),
        };
}
