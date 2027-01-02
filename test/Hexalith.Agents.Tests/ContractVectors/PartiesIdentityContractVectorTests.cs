using Shouldly;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Story 5.28 (R2, R8): deterministic offline contract-vector certification of Agents' side of
/// Parties Story 13 (<c>EXT-PARTIES-IDENTITY-1</c>) Branch B <c>PartyId</c> derivation and Cases 1–2
/// (enablement assignment, legacy-ID refusal, create-only provisioning retries/conflicts,
/// post-provisioning mutation refusal, and tenant-scoped Agents membership request validation).
/// </summary>
public sealed class PartiesIdentityContractVectorTests
{
    private const string SharedAgentId = "01HX0000000000000000000001";
    private const string SecondAgentId = "01HX0000000000000000000002";
    private const string OccupiedAgentId = "01HX0000000000000000000003";
    private const string ExpectedTenantAPartyId = "0000000000TXYDY097JGTSDVEX";
    private const string ExpectedTenantBPartyId = "0000000000T5XCJN74D4TBDG0Y";
    private const string ExpectedTenantASecondPartyId = "00000000003GG6A4V84316WHYP";
    private const string ExpectedTenantAFingerprint = "7be3b510fb27def0b3e02e22ee73c80ed262ce20bcbb481ec43f3c9bd03580d8";
    private const string ExpectedTenantBFingerprint = "664d844b16f6f8d1733a3ba87245a655cad0554677dde2059f63212317b8b881";
    private const string AlternateOrganizationPartyId = "01HX0000000000000000000099";
    private const string LogicalProvisionId = "01HX0000000000000000000010";
    private const string AlternateLogicalId = "01HX0000000000000000000015";
    private const string ProvisionCreatedAt = "2027-01-01T12:00:00+00:00";

    /// <summary>
    /// Confirms Branch B <c>PartyId</c> derivation matches Parties Story 13's exact Crockford Base32
    /// outputs, uses reserved prefix <c>"0000000000"</c>, produces distinct canonical ULIDs across
    /// tenants sharing one <c>AgentId</c>, and differs from the legacy <c>"agent-{AgentId}"</c> string.
    /// </summary>
    [Fact]
    public void BranchBPartyIdDerivationMatchesPartiesOracleAndSeparatesTenants()
    {
        string tenantAPartyId = PartiesBranchBIdentityContract.DerivePartyId("tenant-a", SharedAgentId);
        string tenantBPartyId = PartiesBranchBIdentityContract.DerivePartyId("tenant-b", SharedAgentId);
        string tenantASecondPartyId = PartiesBranchBIdentityContract.DerivePartyId("tenant-a", SecondAgentId);

        tenantAPartyId.ShouldBe(ExpectedTenantAPartyId);
        tenantBPartyId.ShouldBe(ExpectedTenantBPartyId);
        tenantASecondPartyId.ShouldBe(ExpectedTenantASecondPartyId);

        tenantAPartyId.ShouldStartWith("0000000000");
        tenantBPartyId.ShouldStartWith("0000000000");
        PartiesBranchBIdentityContract.IsCanonicalUlid(tenantAPartyId).ShouldBeTrue();
        PartiesBranchBIdentityContract.IsCanonicalUlid(tenantBPartyId).ShouldBeTrue();
        tenantAPartyId.ShouldNotBe(tenantBPartyId);

        // NUL delimiter prevents concatenation boundary collisions.
        PartiesBranchBIdentityContract.DerivePartyId("a", "bc")
            .ShouldNotBe(PartiesBranchBIdentityContract.DerivePartyId("ab", "c"));

        // Legacy format is explicitly recognized and rejected as non-Branch-B.
        string legacyId = $"agent-{SharedAgentId}";
        PartiesBranchBIdentityContract.IsLegacyAgentPartyId(legacyId).ShouldBeTrue();
        PartiesBranchBIdentityContract.IsCanonicalUlid(legacyId).ShouldBeFalse();
        tenantAPartyId.ShouldNotBe(legacyId);
    }

    /// <summary>
    /// Confirms Cases 1–2 assignment, unauthorized enablement, second-assignment refusal,
    /// lost-ack/simultaneous exact retry receipt preservation, divergent and occupied conflict refusal,
    /// legacy-ID and post-provisioning link/replace refusal, and exact same-tenant membership validation
    /// across both synthetic tenants (<c>tenant-a</c>, <c>tenant-b</c>) sharing one canonical <c>AgentId</c>.
    /// </summary>
    [Theory]
    [InlineData("tenant-a", "tenant-b", ExpectedTenantAPartyId, ExpectedTenantAFingerprint)]
    [InlineData("tenant-b", "tenant-a", ExpectedTenantBPartyId, ExpectedTenantBFingerprint)]
    public void CasesOneAndTwoIdentityLifecycleAndMembershipVectorsMatchPartiesContract(
        string tenantId,
        string foreignTenantId,
        string expectedPartyId,
        string expectedFingerprint)
    {
        string occupiedPartyId = PartiesBranchBIdentityContract.DerivePartyId(tenantId, OccupiedAgentId);
        var state = new PartiesTenantIdentityVectorState(tenantId, occupiedPartyId);

        PartiesProvisioningIntentVector validIntent = PartiesProvisioningIntentVector.Create(
            tenantId,
            SharedAgentId,
            LogicalProvisionId,
            ProvisionCreatedAt);
        validIntent.PartyId.ShouldBe(expectedPartyId);
        validIntent.CreationFingerprint.ShouldBe(expectedFingerprint);

        // Pre-provisioning membership request must fail closed.
        state.EvaluateMembershipRequest(tenantId, expectedPartyId, "AiAgent", "Member").ShouldBe("Denied");

        // Non-canonical AgentIds (lowercase ULID, overflow leading digit '8', truncated) must fail assignment.
        foreach (string malformedAgentId in new[] { SharedAgentId.ToLowerInvariant(), "8" + SharedAgentId[1..], SharedAgentId[..25] })
        {
            PartiesProvisioningIntentVector badAgentIntent = PartiesProvisioningIntentVector.Create(
                tenantId,
                malformedAgentId,
                LogicalProvisionId,
                ProvisionCreatedAt);
            state.EvaluateEnablement("operator", badAgentIntent).ShouldBe("Denied", malformedAgentId);
        }

        // Case 1: unauthorized-enable -> Denied.
        state.EvaluateEnablement("unauthorized", validIntent).ShouldBe("Denied");
        state.Assignment.ShouldBeNull();

        // Legacy PartyId at assignment -> Denied.
        PartiesProvisioningIntentVector legacyIntent = PartiesProvisioningIntentVector.Create(
            tenantId,
            SharedAgentId,
            LogicalProvisionId,
            ProvisionCreatedAt,
            partyIdOverride: $"agent-{SharedAgentId}");
        state.EvaluateEnablement("operator", legacyIntent).ShouldBe("Denied");
        state.Assignment.ShouldBeNull();

        // Case 1: operator-enable -> Assigned with hexa's Branch B PartyId.
        state.EvaluateEnablement("operator", validIntent).ShouldBe("Assigned");
        state.Assignment.ShouldBe(validIntent);

        // Case 1: second-assignment -> Denied (preserves original assignment).
        PartiesProvisioningIntentVector secondAgentIntent = PartiesProvisioningIntentVector.Create(
            tenantId,
            SecondAgentId,
            AlternateLogicalId,
            ProvisionCreatedAt);
        state.EvaluateEnablement("operator", secondAgentIntent).ShouldBe("Denied");
        state.Assignment.ShouldBe(validIntent);

        // Case 1: unauthorized provisioner roles, second agent, legacy ID, and tampered initial fingerprint -> refused before creation.
        state.EvaluateProvisioning("wrongRole", validIntent, "source-1").ShouldBe("Denied");
        state.EvaluateProvisioning("unauthorized", validIntent, "source-1").ShouldBe("Denied");
        state.EvaluateProvisioning("writer", validIntent, "source-1").ShouldBe("Denied");
        state.EvaluateProvisioning("provisioner", secondAgentIntent, "source-1").ShouldBe("Denied");
        state.EvaluateProvisioning("provisioner", legacyIntent, "source-1").ShouldBe("Denied");
        state.EvaluateProvisioning(
            "provisioner",
            validIntent with { CreationFingerprint = new string('0', 64) },
            "source-1").ShouldBe("Conflict");
        state.CreatedIdentitiesCount.ShouldBe(0);

        // Case 1 & 2: initial provisioning + lost-ack retry + simultaneous exact retries preserve one receipt.
        state.EvaluateProvisioning("provisioner", validIntent, "source-1").ShouldBe("Receipt");
        var originalReceipt = state.ProvisioningReceipt.ShouldNotBeNull();
        originalReceipt.ProvisioningRevision.ShouldBe(4);
        state.CreatedIdentitiesCount.ShouldBe(1);

        // Lost-ack retry and two simultaneous retries carrying exact immutable intent.
        state.EvaluateProvisioning("provisioner", validIntent, "source-1").ShouldBe("Receipt");
        state.EvaluateProvisioning("provisioner", validIntent, "source-1").ShouldBe("Receipt");
        state.EvaluateProvisioning("provisioner", validIntent, "source-1").ShouldBe("Receipt");
        state.ProvisioningReceipt.ShouldBe(originalReceipt);
        state.CreatedIdentitiesCount.ShouldBe(1);

        // Case 2: divergent retries (changed CreationFingerprint, LogicalId, CreatedAt) -> Conflict.
        state.EvaluateProvisioning(
            "provisioner",
            validIntent with { CreationFingerprint = new string('f', 64) },
            "source-1").ShouldBe("Conflict");
        state.EvaluateProvisioning(
            "provisioner",
            validIntent with { LogicalId = AlternateLogicalId },
            "source-1").ShouldBe("Conflict");
        state.EvaluateProvisioning(
            "provisioner",
            validIntent with { CreatedAt = "2027-01-01T11:59:59+00:00" },
            "source-1").ShouldBe("Conflict");

        // Case 2: occupied unmarked Organization -> Conflict.
        PartiesProvisioningIntentVector occupiedIntent = PartiesProvisioningIntentVector.Create(
            tenantId,
            OccupiedAgentId,
            LogicalProvisionId,
            ProvisionCreatedAt);
        state.EvaluateProvisioning("provisioner", occupiedIntent, "source-1").ShouldBe("Conflict");
        state.ProvisioningReceipt.ShouldBe(originalReceipt);
        state.CreatedIdentitiesCount.ShouldBe(1);

        // Case 2: post-provisioning link, replace, and legacy PartyId mutations -> Denied.
        PartiesTenantIdentityVectorState.EvaluatePostProvisioningIdentityMutation("link", AlternateOrganizationPartyId).ShouldBe("Denied");
        PartiesTenantIdentityVectorState.EvaluatePostProvisioningIdentityMutation("replace", AlternateOrganizationPartyId).ShouldBe("Denied");
        PartiesTenantIdentityVectorState.EvaluatePostProvisioningIdentityMutation("link", $"agent-{SharedAgentId}").ShouldBe("Denied");
        PartiesTenantIdentityVectorState.EvaluatePostProvisioningIdentityMutation("replace", $"agent-{SharedAgentId}").ShouldBe("Denied");
        PartiesTenantIdentityVectorState.EvaluatePostProvisioningIdentityMutation("replace", expectedPartyId).ShouldBe("Denied");
        state.ProvisioningReceipt.ShouldBe(originalReceipt);

        // Case 2: mismatched tenant, mismatched Organization PartyId, legacy ID, or wrong participant type/role -> Denied.
        state.EvaluateMembershipRequest(foreignTenantId, expectedPartyId, "AiAgent", "Member").ShouldBe("Denied");
        state.EvaluateMembershipRequest(tenantId, AlternateOrganizationPartyId, "AiAgent", "Member").ShouldBe("Denied");
        state.EvaluateMembershipRequest(tenantId, $"agent-{SharedAgentId}", "AiAgent", "Member").ShouldBe("Denied");
        state.EvaluateMembershipRequest(tenantId, expectedPartyId, "Organization", "Member").ShouldBe("Denied");
        state.EvaluateMembershipRequest(tenantId, expectedPartyId, "AiAgent", "Facilitator").ShouldBe("Denied");
        state.Membership.ShouldBeNull();

        // Case 2: exact same-tenant (TenantId, Branch B PartyId, AiAgent, Member) -> Joined.
        state.EvaluateMembershipRequest(tenantId, expectedPartyId, "AiAgent", "Member").ShouldBe("Joined");
        state.Membership.ShouldBe((tenantId, expectedPartyId, "AiAgent", "Member"));
    }
}
