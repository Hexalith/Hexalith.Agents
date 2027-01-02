using System.Security.Cryptography;
using System.Text;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Offline Branch B <c>PartyId</c> derivation and identifier validation rules matching
/// Parties Story 13 (<c>EXT-PARTIES-IDENTITY-1</c>, <c>eng/installed-identity/scenarios.py</c>).
/// </summary>
internal static class PartiesBranchBIdentityContract
{
    private const string CrockfordAlphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const string DerivationPrefix = "hexalith-agent-party-v1";
    private const string ReservedPrefix = "0000000000";

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Derives <c>hexa</c>'s deterministic Branch B <c>PartyId</c> from the UTF-8 bytes of
    /// <c>"hexalith-agent-party-v1\0" + tenantId + "\0" + agentId</c>:
    /// <c>"0000000000"</c> followed by 16 Crockford Base32 characters of the big-endian top 80 SHA-256 bits.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="agentId">The canonical Agent identifier.</param>
    /// <returns>The 26-character reserved-namespace Crockford Base32 <c>PartyId</c>.</returns>
    internal static string DerivePartyId(string tenantId, string agentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);

        byte[] input = StrictUtf8.GetBytes($"{DerivationPrefix}\0{tenantId}\0{agentId}");
        byte[] hash = SHA256.HashData(input);

        // Big-endian top 80 bits (first 10 bytes) encoded as 16 x 5-bit Crockford Base32 symbols.
        UInt128 top80 = 0;
        for (int i = 0; i < 10; i++)
        {
            top80 = (top80 << 8) | hash[i];
        }

        Span<char> suffix = stackalloc char[16];
        for (int i = 0; i < 16; i++)
        {
            int shift = 75 - (i * 5);
            int symbolIndex = (int)((top80 >> shift) & 31);
            suffix[i] = CrockfordAlphabet[symbolIndex];
        }

        return ReservedPrefix + new string(suffix);
    }

    /// <summary>
    /// Determines whether <paramref name="value"/> is a canonical 26-character uppercase Crockford Base32 ULID
    /// with leading character in <c>'0'..'7'</c>.
    /// </summary>
    /// <param name="value">The candidate identifier.</param>
    /// <returns><see langword="true"/> when canonical; otherwise <see langword="false"/>.</returns>
    internal static bool IsCanonicalUlid(string? value)
    {
        if (value is not { Length: 26 } || value[0] < '0' || value[0] > '7')
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            if (!CrockfordAlphabet.Contains(value[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Determines whether <paramref name="partyId"/> uses the retired legacy <c>"agent-{AgentId}"</c> prefix.
    /// </summary>
    /// <param name="partyId">The candidate Party identifier.</param>
    /// <returns><see langword="true"/> when the value carries the legacy <c>"agent-"</c> format.</returns>
    internal static bool IsLegacyAgentPartyId(string? partyId)
        => !string.IsNullOrWhiteSpace(partyId)
            && partyId.StartsWith("agent-", StringComparison.OrdinalIgnoreCase);
}
