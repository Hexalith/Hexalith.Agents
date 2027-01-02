namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Lean offline contract-vector state machine certifying Agents' side of Parties Story 13 Cases 1–2:
/// initial tenant assignment, legacy-ID and post-provisioning mutation refusal, create-only provisioning
/// retries and conflict detection, and same-tenant membership request validation.
/// </summary>
internal sealed class PartiesTenantIdentityVectorState
{
    private const string PlatformOperatorPrincipal = "operator";
    private const string ProvisionerRole = "provisioner";
    private const string ExpectedParticipantType = "AiAgent";
    private const string ExpectedParticipantRole = "Member";

    private readonly string _tenantId;
    private readonly string _occupiedUnmarkedPartyId;

    private PartiesProvisioningIntentVector? _assignment;
    private (PartiesProvisioningIntentVector Intent, int ProvisioningRevision, string SourceId)? _receipt;
    private int _createdIdentitiesCount;
    private (string TenantId, string PartyId, string ParticipantType, string ParticipantRole)? _membership;

    /// <summary>
    /// Initializes a clean tenant contract-vector partition.
    /// </summary>
    /// <param name="tenantId">The synthetic tenant identifier.</param>
    /// <param name="occupiedUnmarkedPartyId">The Branch B <c>PartyId</c> pre-occupied by an unmarked Organization.</param>
    internal PartiesTenantIdentityVectorState(string tenantId, string occupiedUnmarkedPartyId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(occupiedUnmarkedPartyId);
        _tenantId = tenantId;
        _occupiedUnmarkedPartyId = occupiedUnmarkedPartyId;
    }

    /// <summary>Gets the recorded initial assignment intent, if any.</summary>
    internal PartiesProvisioningIntentVector? Assignment => _assignment;

    /// <summary>Gets the recorded provisioning receipt, if any.</summary>
    internal (PartiesProvisioningIntentVector Intent, int ProvisioningRevision, string SourceId)? ProvisioningReceipt => _receipt;

    /// <summary>Gets the total number of distinct provisioned Agent identities created in this tenant.</summary>
    internal int CreatedIdentitiesCount => _createdIdentitiesCount;

    /// <summary>Gets the admitted Agents-side membership tuple, if any.</summary>
    internal (string TenantId, string PartyId, string ParticipantType, string ParticipantRole)? Membership => _membership;

    /// <summary>
    /// Evaluates initial tenant enablement assignment (<c>operator-enable</c>, <c>unauthorized-enable</c>,
    /// <c>second-assignment</c>, or legacy ID refusal).
    /// </summary>
    /// <param name="principalRole">The submitting principal role.</param>
    /// <param name="intent">The requested Branch B assignment intent.</param>
    /// <returns><c>"Assigned"</c> on valid first enablement; otherwise <c>"Denied"</c>.</returns>
    internal string EvaluateEnablement(string principalRole, PartiesProvisioningIntentVector intent)
    {
        ArgumentNullException.ThrowIfNull(intent);

        if (!string.Equals(principalRole, PlatformOperatorPrincipal, StringComparison.Ordinal)
            || _assignment is not null
            || !string.Equals(intent.TenantId, _tenantId, StringComparison.Ordinal)
            || !PartiesBranchBIdentityContract.IsCanonicalUlid(intent.AgentId)
            || PartiesBranchBIdentityContract.IsLegacyAgentPartyId(intent.PartyId)
            || !string.Equals(
                intent.PartyId,
                PartiesBranchBIdentityContract.DerivePartyId(_tenantId, intent.AgentId),
                StringComparison.Ordinal))
        {
            return "Denied";
        }

        _assignment = intent;
        return "Assigned";
    }

    /// <summary>
    /// Evaluates create-only provisioning, exact retries (<c>lost-ack</c>/<c>simultaneous</c>),
    /// legacy-ID refusal, divergent-intent refusal, and occupied-unmarked-Organization refusal.
    /// </summary>
    /// <param name="callerRole">The caller workload role.</param>
    /// <param name="intent">The submitted provisioning intent.</param>
    /// <param name="sourceId">The synthetic provisioning source identifier.</param>
    /// <returns>
    /// <c>"Receipt"</c> on initial creation or exact retry, <c>"Denied"</c> on legacy-ID or unauthorized caller,
    /// or <c>"Conflict"</c> on divergent retry or occupied unmarked Organization.
    /// </returns>
    internal string EvaluateProvisioning(string callerRole, PartiesProvisioningIntentVector intent, string sourceId)
    {
        ArgumentNullException.ThrowIfNull(intent);

        if (PartiesBranchBIdentityContract.IsLegacyAgentPartyId(intent.PartyId))
        {
            return "Denied";
        }

        if (!string.Equals(callerRole, ProvisionerRole, StringComparison.Ordinal)
            || !string.Equals(intent.TenantId, _tenantId, StringComparison.Ordinal)
            || intent.ContractVersion != 1)
        {
            return "Denied";
        }

        if (string.Equals(intent.PartyId, _occupiedUnmarkedPartyId, StringComparison.Ordinal))
        {
            return "Conflict";
        }

        if (_assignment is null || !string.Equals(intent.AgentId, _assignment.AgentId, StringComparison.Ordinal))
        {
            return "Denied";
        }

        string expectedPartyId = PartiesBranchBIdentityContract.DerivePartyId(_tenantId, intent.AgentId);
        if (!string.Equals(intent.PartyId, expectedPartyId, StringComparison.Ordinal))
        {
            return "Denied";
        }

        if (_receipt is { } existing)
        {
            return existing.Intent == intent ? "Receipt" : "Conflict";
        }

        string expectedFingerprint = PartiesProvisioningIntentVector.ComputeFingerprint(
            intent.AgentId,
            intent.ContractVersion,
            intent.CreatedAt,
            intent.LogicalId,
            intent.PartyId,
            intent.TenantId);
        if (!string.Equals(intent.CreationFingerprint, expectedFingerprint, StringComparison.Ordinal))
        {
            return "Conflict";
        }

        _receipt = (intent, ProvisioningRevision: 4, sourceId);
        _createdIdentitiesCount++;
        return "Receipt";
    }

    /// <summary>
    /// Evaluates post-provisioning identity link or replacement attempts (<c>link</c>, <c>replace</c>, <c>legacy</c>).
    /// Branch B identity is create-only and immutable for the tenant's lifetime; every link or replace is denied.
    /// </summary>
    /// <param name="operation">The attempted mutation (<c>"link"</c> or <c>"replace"</c>).</param>
    /// <param name="candidatePartyId">The candidate Party identifier.</param>
    /// <returns>Always <c>"Denied"</c>.</returns>
    internal static string EvaluatePostProvisioningIdentityMutation(string operation, string candidatePartyId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(candidatePartyId);

        // Whether already provisioned or carrying a legacy/alternate ID, V1 forbids link/replace mutations.
        return "Denied";
    }

    /// <summary>
    /// Evaluates an Agents-side Conversations membership request for <c>hexa</c>.
    /// Admits only the exact same-tenant tuple <c>(TenantId, Branch B PartyId, AiAgent, Member)</c>.
    /// </summary>
    /// <param name="requestTenantId">The requested tenant identifier.</param>
    /// <param name="partyId">The requested participant Party identifier.</param>
    /// <param name="participantType">The requested participant type.</param>
    /// <param name="participantRole">The requested participant role.</param>
    /// <returns><c>"Joined"</c> when exact same-tenant Branch B tuple matches; otherwise <c>"Denied"</c>.</returns>
    internal string EvaluateMembershipRequest(
        string requestTenantId,
        string partyId,
        string participantType,
        string participantRole)
    {
        if (_receipt is not { } provisioned
            || PartiesBranchBIdentityContract.IsLegacyAgentPartyId(partyId)
            || !string.Equals(requestTenantId, _tenantId, StringComparison.Ordinal)
            || !string.Equals(partyId, provisioned.Intent.PartyId, StringComparison.Ordinal)
            || !string.Equals(participantType, ExpectedParticipantType, StringComparison.Ordinal)
            || !string.Equals(participantRole, ExpectedParticipantRole, StringComparison.Ordinal))
        {
            return "Denied";
        }

        _membership = (requestTenantId, partyId, participantType, participantRole);
        return "Joined";
    }
}
