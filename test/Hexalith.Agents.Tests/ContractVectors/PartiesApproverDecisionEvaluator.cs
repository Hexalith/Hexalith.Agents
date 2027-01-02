namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Certified offline AD-8 configuration and runtime decision evaluator matching Parties Story 13
/// (<c>EXT-PARTIES-IDENTITY-1</c>) Case 6 across all 41 vectors without short-circuiting candidate evaluation.
/// </summary>
internal static class PartiesApproverDecisionEvaluator
{
    private static readonly HashSet<string> SupportedActions =
    [
        "configure", "call", "discovery", "edit", "regeneration",
        "approval", "rejection", "abandonment", "recheck", "audit",
    ];

    private static readonly HashSet<string> SupportedSources =
    [
        "predefined", "role", "facilitator",
    ];

    /// <summary>
    /// Evaluates every candidate in <paramref name="candidates"/> without short-circuiting and returns the
    /// AD-8 decision, per-candidate contribution flags in request order, and exact number of visited candidates.
    /// </summary>
    /// <param name="vector">The Case 6 decision vector.</param>
    /// <param name="expectedTenantId">The expected tenant scope.</param>
    /// <param name="expectedPartyIds">The expected candidate Party IDs in request order.</param>
    /// <param name="candidates">The freshly resolved candidate observations in request order.</param>
    /// <param name="excludedActorId">The excluded stable human actor ID, if any.</param>
    /// <returns>The exact decision string, contribution array, and total candidates evaluated.</returns>
    internal static (string Decision, bool[] Contributions, int EvaluatedCandidateCount) Evaluate(
        PartiesApproverDecisionVector vector,
        string expectedTenantId,
        IReadOnlyList<string> expectedPartyIds,
        IReadOnlyList<PartiesApproverCandidateEvidence?> candidates,
        string? excludedActorId)
    {
        ArgumentNullException.ThrowIfNull(vector);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedTenantId);
        ArgumentNullException.ThrowIfNull(expectedPartyIds);
        ArgumentNullException.ThrowIfNull(candidates);

        if (!SupportedActions.Contains(vector.Action)
            || !SupportedSources.Contains(vector.Source)
            || candidates.Count != vector.Count
            || expectedPartyIds.Count != candidates.Count)
        {
            throw new ArgumentException("Vector candidate count, source, or action does not match the closed AD-8 contract.");
        }

        bool[] none = new bool[candidates.Count];
        bool[] contributions = new bool[candidates.Count];
        bool anyUnavailable = !vector.Known;
        bool anyNonHuman = false;
        int evaluatedCount = 0;

        // Always inspect every candidate in request order — never short-circuit on first failure or first match.
        for (int i = 0; i < candidates.Count; i++)
        {
            evaluatedCount++;
            PartiesApproverCandidateEvidence? candidate = candidates[i];
            if (!IsAuthoritativeEvidence(candidate, expectedTenantId, expectedPartyIds[i]))
            {
                anyUnavailable = true;
                continue;
            }

            if (string.Equals(candidate!.Classification, "Organization", StringComparison.Ordinal))
            {
                anyNonHuman = true;
                contributions[i] = false;
                continue;
            }

            if (!string.Equals(candidate.Classification, "Human", StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(candidate.AuthenticatedHumanActorId))
            {
                anyUnavailable = true;
                continue;
            }

            if (string.Equals(vector.Action, "configure", StringComparison.Ordinal))
            {
                contributions[i] = false;
                continue;
            }

            bool isParticipant = i == 0 ? vector.Participant : vector.PeerParticipant;
            bool sourceSatisfied = vector.Source switch
            {
                "predefined" => true,
                "role" => vector.Role,
                "facilitator" => vector.Facilitator,
                _ => false,
            };

            bool notExcluded = excludedActorId is null
                || !string.Equals(candidate.AuthenticatedHumanActorId, excludedActorId, StringComparison.Ordinal);

            contributions[i] = vector.Read && isParticipant && sourceSatisfied && notExcluded;
        }

        if (anyUnavailable)
        {
            return ("ApproverPartyInvalid(Unavailable)", none, evaluatedCount);
        }

        if (string.Equals(vector.Action, "configure", StringComparison.Ordinal))
        {
            if (anyNonHuman)
            {
                return ("ApproverPartyInvalid(NonHuman)", none, evaluatedCount);
            }

            string configDecision = string.Equals(vector.Source, "predefined", StringComparison.Ordinal)
                && candidates.Count < 2
                ? "TooFewApprovers"
                : "Configured";
            return (configDecision, none, evaluatedCount);
        }

        string runtimeDecision = contributions.Any(c => c) ? "Eligible" : "NoEligibleApprover";
        return (runtimeDecision, contributions, evaluatedCount);
    }

    private static bool IsAuthoritativeEvidence(
        PartiesApproverCandidateEvidence? candidate,
        string expectedTenantId,
        string expectedPartyId)
        => candidate is not null
            && string.Equals(candidate.Outcome, "Resolved", StringComparison.Ordinal)
            && candidate.ContractVersion == 1
            && string.Equals(candidate.TenantId, expectedTenantId, StringComparison.Ordinal)
            && string.Equals(candidate.PartyId, expectedPartyId, StringComparison.Ordinal)
            && candidate.IsActive
            && !candidate.IsRestricted
            && !candidate.IsErasingOrErased;
}
