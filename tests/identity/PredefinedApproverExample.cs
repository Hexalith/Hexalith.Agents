using Hexalith.Parties.Client.Abstractions;
using Hexalith.Parties.Contracts.Models;
using Hexalith.Parties.Contracts.ValueObjects;

namespace Hexalith.Agents.Identity.Tests;

/// <summary>Owner contract example only. Each decision obtains new evidence. No Server registration.</summary>
internal static class PredefinedApproverExample
{
    internal static async Task<(string? Refusal, CurrentHumanEvidence? Candidate)> EvaluateAsync(
        IPartiesIdentityClient client, string tenant, string party, bool configuring, bool participantCanRead,
        IReadOnlySet<string> excludedStableActors, CancellationToken token)
    {
        var result = await client.ResolvePredefinedApproverAsync(tenant, new(party), token).ConfigureAwait(false);
        if (result is not { Outcome: PartyIdentityOutcome.Resolved, Evidence: { } e }
            || e.TenantId != tenant || e.PartyId != party || e.ContractVersion != 1
            || !e.IsActive || e.IsRestricted || e.IsErasingOrErased)
            return ("ApproverPartyInvalid(Unavailable)", null);
        if (e.Classification == PartyIdentityClassification.Organization)
            return (configuring ? "ApproverPartyInvalid(NonHuman)" : null, null);
        if (e.Classification != PartyIdentityClassification.Human || e.HumanBinding is not { } binding)
            return ("ApproverPartyInvalid(Unavailable)", null);
        if (!configuring && (!participantCanRead || excludedStableActors.Contains(binding.AuthenticatedHumanActorId)))
            return (null, null);
        return (null, binding);
    }
}
