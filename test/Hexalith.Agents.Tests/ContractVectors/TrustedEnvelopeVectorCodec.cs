using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Offline AD-30 <c>TrustedEnvelope</c> canonical framing, HMAC-SHA-256 delivery tag, and
/// uppercase <c>CanonicalAndTagDigest</c> codec matching Platform Story 12.5 (<c>D1</c>–<c>D3</c>).
/// </summary>
internal static class TrustedEnvelopeVectorCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Encodes the 21 presence-marked fixed AD-30 fields, presence-marked <c>IdempotencyTuple</c>,
    /// 4 presence-marked trailing fields, and presence-free <c>UtcTicks</c> delivery suffix.
    /// </summary>
    /// <param name="input">The envelope identity and delivery fields.</param>
    /// <returns>The exact canonical UTF-8 delivery bytes signed by HMAC-SHA-256.</returns>
    internal static byte[] EncodeDelivery(TrustedEnvelopeVectorInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        string?[] identityFields =
        [
            "trusted-envelope",
            input.SchemaVersion.ToString(CultureInfo.InvariantCulture),
            input.ProfileVersion,
            input.Issuer,
            input.PrincipalKind,
            input.ActorTenantId,
            input.HumanActorId,
            input.PartyId,
            input.BindingVersion?.ToString(CultureInfo.InvariantCulture),
            input.RoleBasis,
            input.WorkflowKind,
            input.WorkflowInstanceId,
            input.Activity,
            input.OnBehalfOfPartyId,
            input.CommandContract,
            input.OperationFamily,
            input.TargetTenantId,
            input.TargetResource,
            input.CorrelationId,
            input.CausationId,
            input.IdempotencyTuple.Count.ToString(CultureInfo.InvariantCulture),
            .. input.IdempotencyTuple,
            input.PayloadFingerprint,
            input.DigestKeyVersion,
            input.Audience,
            input.LogicalCommandId,
        ];

        using var stream = new MemoryStream();
        foreach (string? field in identityFields)
        {
            stream.WriteByte(field is null ? (byte)0 : (byte)1);
            WriteFramed(stream, field ?? string.Empty);
        }

        WriteFramed(stream, input.IssuedAt.UtcTicks.ToString(CultureInfo.InvariantCulture));
        WriteFramed(stream, input.ExpiresAt.UtcTicks.ToString(CultureInfo.InvariantCulture));
        WriteFramed(stream, input.DeliveryNonce);
        WriteFramed(stream, input.SigningKeyVersion);
        return stream.ToArray();
    }

    /// <summary>
    /// Computes the lowercase 64-character hexadecimal HMAC-SHA-256 delivery tag over canonical delivery bytes.
    /// </summary>
    /// <param name="deliveryBytes">The canonical delivery bytes.</param>
    /// <param name="key">The delivery signing key bytes.</param>
    /// <returns>The lowercase 64-character hexadecimal HMAC-SHA-256 tag.</returns>
    internal static string ComputeDeliveryTag(ReadOnlySpan<byte> deliveryBytes, ReadOnlySpan<byte> key)
        => Convert.ToHexStringLower(HMACSHA256.HashData(key, deliveryBytes));

    /// <summary>
    /// Computes the uppercase 64-character hexadecimal <c>CanonicalAndTagDigest</c> accepted by
    /// <c>TrustedEnvelopeReplayAggregate</c>: <c>SHA-256(canonicalDeliveryBytes || raw32ByteTag)</c>.
    /// </summary>
    /// <param name="deliveryBytes">The canonical delivery bytes.</param>
    /// <param name="lowercaseHexTag">The 64-character hexadecimal HMAC-SHA-256 delivery tag.</param>
    /// <returns>The uppercase 64-character hexadecimal replay digest.</returns>
    internal static string ComputeCanonicalAndTagDigest(ReadOnlySpan<byte> deliveryBytes, string lowercaseHexTag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lowercaseHexTag);
        if (lowercaseHexTag.Length != HMACSHA256.HashSizeInBytes * 2
            || !lowercaseHexTag.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f')))
        {
            throw new FormatException("Delivery HMAC tag must be a 64-character lowercase hexadecimal string.");
        }

        byte[] rawTag = Convert.FromHexString(lowercaseHexTag);
        byte[] combined = new byte[checked(deliveryBytes.Length + rawTag.Length)];
        deliveryBytes.CopyTo(combined);
        rawTag.CopyTo(combined, deliveryBytes.Length);
        return Convert.ToHexString(SHA256.HashData(combined));
    }

    /// <summary>
    /// Derives Platform Story 12.5's synthetic delivery HMAC key:
    /// <c>SHA-256("key-canary-932" + "location-canary-581/" + tenant + "/" + purpose + nativeVersion)</c>.
    /// </summary>
    /// <param name="tenant">The synthetic tenant slot (for example <c>"A"</c>).</param>
    /// <param name="purpose">The HMAC purpose (for example <c>"TrustedEnvelope"</c>).</param>
    /// <param name="nativeVersion">The synthetic native key version (for example <c>"17"</c> or <c>"24"</c>).</param>
    /// <returns>The 32-byte synthetic key material.</returns>
    internal static byte[] DerivePlatformSyntheticKey(string tenant, string purpose, string nativeVersion)
    {
        string path = $"location-canary-581/{tenant}/{purpose}";
        return SHA256.HashData(StrictUtf8.GetBytes("key-canary-932" + path + nativeVersion));
    }

    private static void WriteFramed(Stream stream, string value)
    {
        string framed = FormattableString.Invariant($"{value.Length}:{value}\u001F");
        byte[] bytes = StrictUtf8.GetBytes(framed);
        stream.Write(bytes, 0, bytes.Length);
    }
}
