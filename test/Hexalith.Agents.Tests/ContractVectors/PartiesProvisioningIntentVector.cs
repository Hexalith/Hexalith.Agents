using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Represents the immutable versioned Branch B provisioning intent used across Parties Story 13 Cases 1–2.
/// </summary>
/// <param name="TenantId">The target tenant identifier.</param>
/// <param name="AgentId">The canonical Agent ULID.</param>
/// <param name="PartyId">The derived Branch B <c>PartyId</c>.</param>
/// <param name="ContractVersion">The immutable provisioning contract version (<c>1</c>).</param>
/// <param name="LogicalId">The create-only provisioning logical ULID.</param>
/// <param name="CreatedAt">The ISO-8601 UTC creation timestamp.</param>
/// <param name="CreationFingerprint">The canonical SHA-256 fingerprint of the identity fields.</param>
internal sealed record PartiesProvisioningIntentVector(
    string TenantId,
    string AgentId,
    string PartyId,
    int ContractVersion,
    string LogicalId,
    string CreatedAt,
    string CreationFingerprint)
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Builds a canonical Branch B provisioning intent matching Parties Story 13 <c>scenarios.py</c>.
    /// </summary>
    /// <param name="tenantId">The target tenant identifier.</param>
    /// <param name="agentId">The canonical Agent ULID.</param>
    /// <param name="logicalId">The provisioning logical ULID.</param>
    /// <param name="createdAt">The UTC timestamp formatted to seconds.</param>
    /// <param name="partyIdOverride">Optional override for testing legacy or substituted Party IDs.</param>
    /// <returns>The immutable provisioning intent with its canonical SHA-256 creation fingerprint.</returns>
    internal static PartiesProvisioningIntentVector Create(
        string tenantId,
        string agentId,
        string logicalId,
        string createdAt,
        string? partyIdOverride = null)
    {
        string partyId = partyIdOverride ?? PartiesBranchBIdentityContract.DerivePartyId(tenantId, agentId);
        string fingerprint = ComputeFingerprint(agentId, contractVersion: 1, createdAt, logicalId, partyId, tenantId);
        return new PartiesProvisioningIntentVector(
            tenantId,
            agentId,
            partyId,
            ContractVersion: 1,
            logicalId,
            createdAt,
            fingerprint);
    }

    /// <summary>
    /// Computes the lowercase SHA-256 digest of sorted-key compact JSON matching Parties <c>gate.digest</c>.
    /// </summary>
    /// <param name="agentId">The Agent identifier.</param>
    /// <param name="contractVersion">The contract version.</param>
    /// <param name="createdAt">The creation timestamp string.</param>
    /// <param name="logicalId">The logical identifier.</param>
    /// <param name="partyId">The Party identifier.</param>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <returns>The lowercase 64-character hexadecimal SHA-256 fingerprint.</returns>
    internal static string ComputeFingerprint(
        string agentId,
        int contractVersion,
        string createdAt,
        string logicalId,
        string partyId,
        string tenantId)
    {
        string canonicalJson = FormattableString.Invariant(
            $"{{\"agentId\":\"{agentId}\",\"contractVersion\":{contractVersion.ToString(CultureInfo.InvariantCulture)},\"createdAt\":\"{createdAt}\",\"logicalId\":\"{logicalId}\",\"partyId\":\"{partyId}\",\"tenantId\":\"{tenantId}\"}}");
        return Convert.ToHexStringLower(SHA256.HashData(StrictUtf8.GetBytes(canonicalJson)));
    }
}
