using Shouldly;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Story 5.28 (R7, R10): certified offline AD-8 41-vector configuration and runtime action matrix
/// matching Parties Story 13 (<c>EXT-PARTIES-IDENTITY-1</c>) Case 6 (<c>cases.json</c> / <c>scenarios.py</c>).
/// This compiled test suite is Agents' certified AD-8 vector authority; <c>tests/identity/PredefinedApproverExample.cs</c>
/// remains untouched for Parties Story 12's consumer verification harness.
/// </summary>
public sealed class PartiesAd8ContractVectorTests
{
    private const string TenantId = "tenant-a";
    private const string PersonPartyId = "01HX0000000000000000000101";
    private const string PeerPartyId = "01HX0000000000000000000102";
    private const string AgentOrganizationPartyId = "0000000000TXYDY097JGTSDVEX";
    private const string PersonActorId = "01HX0000000000000000000201";
    private const string PeerActorId = "01HX0000000000000000000202";

    /// <summary>
    /// All 41 Parties Story 13 Case 6 vectors in exact manifest order paired with their independently
    /// verified <c>(decision, contributions[])</c> verdicts from <c>eng/installed-identity/scenarios.py</c>.
    /// </summary>
    public static TheoryData<PartiesApproverDecisionVector, string, bool[]> AllFortyOneCaseSixVectors => new()
    {
        // 1–10: configure + all 9 runtime actions
        { Vector("configure", "configure", "predefined", 2, peerParticipant: false), "Configured", [false, false] },
        { Vector("call", "call", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("discovery", "discovery", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("edit", "edit", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("regeneration", "regeneration", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("approval", "approval", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("rejection", "rejection", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("abandonment", "abandonment", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("recheck", "recheck", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },
        { Vector("audit", "audit", "predefined", 2, peerParticipant: true), "Eligible", [true, true] },

        // 11–13: configure organization / uncertain / unavailable
        { Vector("configure-organization", "configure", "predefined", 2, organization: true), "ApproverPartyInvalid(NonHuman)", [false, false] },
        { Vector("configure-uncertain", "configure", "predefined", 2, known: false), "ApproverPartyInvalid(Unavailable)", [false, false] },
        { Vector("configure-unavailable", "configure", "predefined", 2, unavailable: true), "ApproverPartyInvalid(Unavailable)", [false, false] },

        // 14–16: approval organization / uncertain / unavailable
        { Vector("approval-organization", "approval", "predefined", 2, organization: true), "NoEligibleApprover", [false, false] },
        { Vector("approval-uncertain", "approval", "predefined", 2, known: false), "ApproverPartyInvalid(Unavailable)", [false, false] },
        { Vector("approval-unavailable", "approval", "predefined", 2, unavailable: true), "ApproverPartyInvalid(Unavailable)", [false, false] },

        // 17–20: single, facilitator-only, approval-organization-peer, requester-alias-peer
        { Vector("single", "configure", "predefined", 1), "TooFewApprovers", [false] },
        { Vector("facilitator-only", "configure", "facilitator", 0), "Configured", [] },
        { Vector("approval-organization-peer", "approval", "predefined", 2, organization: true, peerParticipant: true), "Eligible", [false, true] },
        { Vector("requester-alias-peer", "regeneration", "predefined", 2, exclusion: "requester", peerParticipant: true), "Eligible", [false, true] },

        // 21–25: predefined source x 5 flags
        { Vector("predefined", "approval", "predefined", 2), "Eligible", [true, false] },
        { Vector("predefined-no-participant", "approval", "predefined", 2, participant: false), "NoEligibleApprover", [false, false] },
        { Vector("predefined-no-read", "approval", "predefined", 2, read: false), "NoEligibleApprover", [false, false] },
        { Vector("predefined-no-role", "approval", "predefined", 2, role: false), "Eligible", [true, false] },
        { Vector("predefined-no-facilitator", "approval", "predefined", 2, facilitator: false), "Eligible", [true, false] },

        // 26–30: role source x 5 flags
        { Vector("role", "approval", "role", 1), "Eligible", [true] },
        { Vector("role-no-participant", "approval", "role", 1, participant: false), "NoEligibleApprover", [false] },
        { Vector("role-no-read", "approval", "role", 1, read: false), "NoEligibleApprover", [false] },
        { Vector("role-no-role", "approval", "role", 1, role: false), "NoEligibleApprover", [false] },
        { Vector("role-no-facilitator", "approval", "role", 1, facilitator: false), "Eligible", [true] },

        // 31–35: facilitator source x 5 flags
        { Vector("facilitator", "approval", "facilitator", 1), "Eligible", [true] },
        { Vector("facilitator-no-participant", "approval", "facilitator", 1, participant: false), "NoEligibleApprover", [false] },
        { Vector("facilitator-no-read", "approval", "facilitator", 1, read: false), "NoEligibleApprover", [false] },
        { Vector("facilitator-no-role", "approval", "facilitator", 1, role: false), "Eligible", [true] },
        { Vector("facilitator-no-facilitator", "approval", "facilitator", 1, facilitator: false), "NoEligibleApprover", [false] },

        // 36–41: 3 actor exclusions x alias / unrelated
        { Vector("caller-alias", "regeneration", "predefined", 2, exclusion: "caller"), "NoEligibleApprover", [false, false] },
        { Vector("caller-other", "regeneration", "predefined", 2, exclusion: "caller", unrelated: true), "Eligible", [true, false] },
        { Vector("editor-alias", "regeneration", "predefined", 2, exclusion: "editor"), "NoEligibleApprover", [false, false] },
        { Vector("editor-other", "regeneration", "predefined", 2, exclusion: "editor", unrelated: true), "Eligible", [true, false] },
        { Vector("requester-alias", "regeneration", "predefined", 2, exclusion: "requester"), "NoEligibleApprover", [false, false] },
        { Vector("requester-other", "regeneration", "predefined", 2, exclusion: "requester", unrelated: true), "Eligible", [true, false] },
    };

    /// <summary>
    /// Confirms all 41 Parties Story 13 Case 6 AD-8 vectors match the exact <c>(decision, contributions[])</c>
    /// verdict while evaluating every candidate in the roster without short-circuiting.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllFortyOneCaseSixVectors))]
    public void CaseSixVectorMatchesPartiesExactDecisionAndContributionsWithoutShortCircuiting(
        PartiesApproverDecisionVector vector,
        string expectedDecision,
        bool[] expectedContributions)
    {
        ArgumentNullException.ThrowIfNull(vector);
        (string[] expectedPartyIds, PartiesApproverCandidateEvidence?[] candidates) = BuildRoster(vector);
        string? excludedActorId = vector.Exclusion is null
            ? null
            : vector.Unrelated
                ? PeerActorId
                : PersonActorId;

        (string actualDecision, bool[] actualContributions, int evaluatedCount) =
            PartiesApproverDecisionEvaluator.Evaluate(
                vector,
                TenantId,
                expectedPartyIds,
                candidates,
                excludedActorId);

        evaluatedCount.ShouldBe(vector.Count, vector.Name);
        actualDecision.ShouldBe(expectedDecision, vector.Name);
        actualContributions.ShouldBe(expectedContributions, vector.Name);
    }

    /// <summary>
    /// Confirms the certified AD-8 matrix contains all 41 distinct Parties Story 13 Case 6 vector names
    /// in exact manifest order, covering <c>configure</c> and all 9 runtime actions.
    /// </summary>
    [Fact]
    public void CaseSixMatrixCoversExactlyAllFortyOnePartiesVectors()
    {
        string[] expectedNames =
        [
            "configure", "call", "discovery", "edit", "regeneration",
            "approval", "rejection", "abandonment", "recheck", "audit",
            "configure-organization", "configure-uncertain", "configure-unavailable",
            "approval-organization", "approval-uncertain", "approval-unavailable",
            "single", "facilitator-only", "approval-organization-peer", "requester-alias-peer",
            "predefined", "predefined-no-participant", "predefined-no-read", "predefined-no-role", "predefined-no-facilitator",
            "role", "role-no-participant", "role-no-read", "role-no-role", "role-no-facilitator",
            "facilitator", "facilitator-no-participant", "facilitator-no-read", "facilitator-no-role", "facilitator-no-facilitator",
            "caller-alias", "caller-other", "editor-alias", "editor-other", "requester-alias", "requester-other",
        ];

        string[] actualNames = AllFortyOneCaseSixVectors
            .Select(row => row.Data.Item1.Name)
            .ToArray();

        actualNames.Length.ShouldBe(41);
        actualNames.ShouldBe(expectedNames);
    }

    /// <summary>
    /// Confirms any uncertain, missing, unavailable, inactive, restricted, erasing, foreign-tenant,
    /// wrong-party, wrong-contract-version, or missing-binding candidate fails closed as
    /// <c>ApproverPartyInvalid(Unavailable)</c> with zero contributing candidates while still visiting all candidates.
    /// </summary>
    [Theory]
    [InlineData("first-candidate-null")]
    [InlineData("second-candidate-unavailable-outcome")]
    [InlineData("inactive-candidate")]
    [InlineData("restricted-candidate")]
    [InlineData("erasing-candidate")]
    [InlineData("foreign-tenant-evidence")]
    [InlineData("wrong-party-id-evidence")]
    [InlineData("wrong-contract-version")]
    [InlineData("human-missing-actor-binding")]
    [InlineData("unknown-classification")]
    public void AnyUncertainOrInvalidCandidateFailsClosedWithoutShortCircuiting(string fault)
    {
        PartiesApproverDecisionVector vector = Vector("approval", "approval", "predefined", 2, peerParticipant: true);
        string[] expectedPartyIds = [PersonPartyId, PeerPartyId];

        PartiesApproverCandidateEvidence validPerson = HumanEvidence(PersonPartyId, PersonActorId);
        PartiesApproverCandidateEvidence validPeer = HumanEvidence(PeerPartyId, PeerActorId);

        PartiesApproverCandidateEvidence?[] candidates = fault switch
        {
            "first-candidate-null" => [null, validPeer],
            "second-candidate-unavailable-outcome" => [validPerson, validPeer with { Outcome = "Unavailable" }],
            "inactive-candidate" => [validPerson with { IsActive = false }, validPeer],
            "restricted-candidate" => [validPerson, validPeer with { IsRestricted = true }],
            "erasing-candidate" => [validPerson with { IsErasingOrErased = true }, validPeer],
            "foreign-tenant-evidence" => [validPerson with { TenantId = "tenant-b" }, validPeer],
            "wrong-party-id-evidence" => [validPerson with { PartyId = PeerPartyId }, validPeer],
            "wrong-contract-version" => [validPerson, validPeer with { ContractVersion = 2 }],
            "human-missing-actor-binding" => [validPerson with { AuthenticatedHumanActorId = null }, validPeer],
            "unknown-classification" => [validPerson with { Classification = "Unknown" }, validPeer],
            _ => throw new ArgumentOutOfRangeException(nameof(fault)),
        };

        (string decision, bool[] contributions, int evaluatedCount) =
            PartiesApproverDecisionEvaluator.Evaluate(vector, TenantId, expectedPartyIds, candidates, excludedActorId: null);

        evaluatedCount.ShouldBe(2, fault);
        decision.ShouldBe("ApproverPartyInvalid(Unavailable)", fault);
        contributions.ShouldBe([false, false], fault);
    }

    /// <summary>
    /// Confirms uncertainty takes precedence over <c>Organization</c> without short-circuiting across both
    /// <c>configure</c> and runtime actions, and retired/unknown sources are rejected.
    /// </summary>
    [Fact]
    public void UnavailablePrecedesOrganizationWithoutShortCircuitingAndRetiredCallerSourceIsRejected()
    {
        PartiesApproverCandidateEvidence orgEvidence = new(
            Outcome: "Resolved",
            ContractVersion: 1,
            TenantId: TenantId,
            PartyId: AgentOrganizationPartyId,
            Classification: "Organization",
            IsActive: true,
            IsRestricted: false,
            IsErasingOrErased: false,
            AuthenticatedHumanActorId: null);

        (string configureDecision, bool[] configureContributions, int configureEvaluated) =
            PartiesApproverDecisionEvaluator.Evaluate(
                Vector("configure-org-and-unavailable", "configure", "predefined", 2),
                TenantId,
                [AgentOrganizationPartyId, PeerPartyId],
                [orgEvidence, null],
                excludedActorId: null);

        configureEvaluated.ShouldBe(2);
        configureDecision.ShouldBe("ApproverPartyInvalid(Unavailable)");
        configureContributions.ShouldBe([false, false]);

        (string runtimeDecision, bool[] runtimeContributions, int runtimeEvaluated) =
            PartiesApproverDecisionEvaluator.Evaluate(
                Vector("approval-unavailable-and-org", "approval", "predefined", 2, peerParticipant: true),
                TenantId,
                [PersonPartyId, AgentOrganizationPartyId],
                [null, orgEvidence],
                excludedActorId: null);

        runtimeEvaluated.ShouldBe(2);
        runtimeDecision.ShouldBe("ApproverPartyInvalid(Unavailable)");
        runtimeContributions.ShouldBe([false, false]);

        Should.Throw<ArgumentException>(() => PartiesApproverDecisionEvaluator.Evaluate(
            Vector("retired-caller-source", "configure", "caller", 0),
            TenantId,
            [],
            [],
            excludedActorId: null));
    }

    private static PartiesApproverDecisionVector Vector(
        string name,
        string action,
        string source,
        int count,
        bool participant = true,
        bool peerParticipant = false,
        bool read = true,
        bool role = true,
        bool facilitator = true,
        bool known = true,
        bool organization = false,
        bool unavailable = false,
        string? exclusion = null,
        bool unrelated = false)
        => new(
            name,
            action,
            source,
            count,
            participant,
            peerParticipant,
            read,
            role,
            facilitator,
            known,
            organization,
            unavailable,
            exclusion,
            unrelated);

    private static (string[] PartyIds, PartiesApproverCandidateEvidence?[] Candidates) BuildRoster(
        PartiesApproverDecisionVector vector)
    {
        bool isConfigure = string.Equals(vector.Action, "configure", StringComparison.Ordinal);
        if (isConfigure && vector.Count == 0)
        {
            return ([], []);
        }

        var partyIds = new List<string>(vector.Count) { PersonPartyId };
        var candidates = new List<PartiesApproverCandidateEvidence?>(vector.Count)
        {
            HumanEvidence(PersonPartyId, PersonActorId),
        };

        if (vector.Count == 2)
        {
            partyIds.Add(PeerPartyId);
            candidates.Add(HumanEvidence(PeerPartyId, PeerActorId));
        }

        if (vector.Organization)
        {
            int orgIndex = isConfigure ? candidates.Count - 1 : 0;
            partyIds[orgIndex] = AgentOrganizationPartyId;
            candidates[orgIndex] = new PartiesApproverCandidateEvidence(
                Outcome: "Resolved",
                ContractVersion: 1,
                TenantId: TenantId,
                PartyId: AgentOrganizationPartyId,
                Classification: "Organization",
                IsActive: true,
                IsRestricted: false,
                IsErasingOrErased: false,
                AuthenticatedHumanActorId: null);
        }

        if (vector.Unavailable)
        {
            candidates[^1] = null;
        }

        return (partyIds.ToArray(), candidates.ToArray());
    }

    private static PartiesApproverCandidateEvidence HumanEvidence(string partyId, string actorId)
        => new(
            Outcome: "Resolved",
            ContractVersion: 1,
            TenantId: TenantId,
            PartyId: partyId,
            Classification: "Human",
            IsActive: true,
            IsRestricted: false,
            IsErasingOrErased: false,
            AuthenticatedHumanActorId: actorId);
}
