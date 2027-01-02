using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Hexalith.Agents.Tests.ContractVectors;

/// <summary>
/// Offline SoloOperatorV1 RFC 8785 manifest canonicalizer and constant-time HMAC-SHA-256 verifier
/// used to confirm Agents wire parity with Platform Story 12.5 (<c>EXT-SECRETS-BASE-1</c>).
/// </summary>
internal static class SoloOperatorManifestVectorCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Validates the AD-17 <c>SoloOperatorV1</c> manifest schema, parses with duplicate keys rejected,
    /// decodes the 64-character hexadecimal <c>HmacTag</c> (matching Platform <c>ReleaseManifestCodec.TryRead</c>),
    /// and emits RFC 8785 canonical UTF-8 bytes excluding root <c>HmacTag</c>.
    /// </summary>
    /// <param name="utf8">The raw UTF-8 JSON manifest bytes.</param>
    /// <param name="digestKeyVersion">The validated <c>DigestKeyVersion</c> string on success.</param>
    /// <param name="canonicalBody">The RFC 8785 canonical UTF-8 bytes excluding root <c>HmacTag</c> on success.</param>
    /// <param name="tag">The decoded 32-byte HMAC-SHA-256 tag on success.</param>
    /// <returns><see langword="true"/> when schema and canonicalization succeed; otherwise <see langword="false"/>.</returns>
    internal static bool TryCanonicalize(
        ReadOnlySpan<byte> utf8,
        out string digestKeyVersion,
        out byte[] canonicalBody,
        out byte[] tag)
    {
        digestKeyVersion = string.Empty;
        canonicalBody = [];
        tag = [];

        if (utf8.IsEmpty)
        {
            return false;
        }

        try
        {
            JsonElement root = JsonElement.Parse(utf8, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (!IsValidManifest(root)
                || ReadNonBlankString(root, "DigestKeyVersion") is not { } exactVersion
                || exactVersion.Any(char.IsControl)
                || ReadNonBlankString(root, "HmacTag") is not { Length: HMACSHA256.HashSizeInBytes * 2 } hexTag)
            {
                return false;
            }

            tag = Convert.FromHexString(hexTag);
            digestKeyVersion = exactVersion;
            var builder = new StringBuilder(utf8.Length);
            AppendCanonical(builder, root, isRootObject: true);
            canonicalBody = StrictUtf8.GetBytes(builder.ToString());
            return true;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or ArgumentException)
        {
            digestKeyVersion = string.Empty;
            canonicalBody = [];
            tag = [];
            return false;
        }
    }

    /// <summary>
    /// Verifies a <c>SoloOperatorV1</c> manifest document against the supplied HMAC key using constant-time comparison.
    /// </summary>
    /// <param name="utf8">The raw UTF-8 JSON manifest bytes.</param>
    /// <param name="key">The expected reserved-system <c>ReleaseManifest</c> HMAC key bytes.</param>
    /// <param name="expectedDigestKeyVersion">The expected <c>DigestKeyVersion</c> bound to <paramref name="key"/>.</param>
    /// <param name="canonicalBody">The canonical UTF-8 bytes when canonicalization succeeded.</param>
    /// <param name="computedTagHex">The computed lowercase 64-hex HMAC-SHA-256 tag when canonicalization succeeded.</param>
    /// <returns><see langword="true"/> when structure, version binding, and constant-time tag comparison all succeed.</returns>
    internal static bool TryVerify(
        ReadOnlySpan<byte> utf8,
        ReadOnlySpan<byte> key,
        string expectedDigestKeyVersion,
        out byte[] canonicalBody,
        out string computedTagHex)
    {
        computedTagHex = string.Empty;
        if (!TryCanonicalize(utf8, out string version, out canonicalBody, out byte[] providedTag))
        {
            return false;
        }

        if (!string.Equals(version, expectedDigestKeyVersion, StringComparison.Ordinal))
        {
            return false;
        }

        byte[] computedTag = HMACSHA256.HashData(key, canonicalBody);
        computedTagHex = Convert.ToHexStringLower(computedTag);
        return CryptographicOperations.FixedTimeEquals(computedTag, providedTag);
    }

    private static string? ReadNonBlankString(JsonElement obj, string propertyName)
        => obj.TryGetProperty(propertyName, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            && value.GetString() is { } text
            && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;

    private static bool IsNonEmptyArray(JsonElement value)
        => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0;

    private static bool IsValidManifest(JsonElement root)
        => root.ValueKind == JsonValueKind.Object
            && ReadNonBlankString(root, "AssuranceProfile") == "SoloOperatorV1"
            && ReadNonBlankString(root, "ReleaseProfile") is "RQ-R0" or "RQ-R1a" or "RQ-R1b"
            && ReadNonBlankString(root, "TopologyPosture") is "SingleNodePilot" or "OffNodeResilient"
            && ReadNonBlankString(root, "ManifestVersion") is not null
            && root.TryGetProperty("OperationGateMatrixVersion", out JsonElement matrix)
            && matrix.ValueKind == JsonValueKind.Number
            && matrix.TryGetInt32(out int matrixVersion)
            && matrixVersion == 9
            && root.TryGetProperty("IssuedAt", out JsonElement issued)
            && issued.ValueKind == JsonValueKind.String
            && issued.GetString() is { Length: >= 20 } timestamp
            && timestamp.EndsWith('Z')
            && issued.TryGetDateTimeOffset(out _)
            && root.TryGetProperty("DecisionPins", out JsonElement pins)
            && IsNonEmptyArray(pins)
            && pins.EnumerateArray().All(IsValidPin);

    private static bool IsValidPin(JsonElement pin)
        => pin.ValueKind == JsonValueKind.Object
            && ReadNonBlankString(pin, "DecisionId") is not null
            && ReadNonBlankString(pin, "DecisionVersion") is not null
            && ReadNonBlankString(pin, "Outcome") is not null
            && pin.TryGetProperty("AffectedEvaluations", out JsonElement affected)
            && IsNonEmptyArray(affected)
            && affected.EnumerateArray().All(
                item => item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()));

    private static void AppendCanonical(StringBuilder text, JsonElement value, bool isRootObject = false)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                text.Append('{');
                bool first = true;
                foreach (JsonProperty property in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    if (isRootObject && property.NameEquals("HmacTag"))
                    {
                        continue;
                    }

                    if (!first)
                    {
                        text.Append(',');
                    }

                    first = false;
                    AppendString(text, property.Name);
                    text.Append(':');
                    AppendCanonical(text, property.Value);
                }

                text.Append('}');
                break;

            case JsonValueKind.Array:
                text.Append('[');
                int index = 0;
                foreach (JsonElement element in value.EnumerateArray())
                {
                    if (index++ != 0)
                    {
                        text.Append(',');
                    }

                    AppendCanonical(text, element);
                }

                text.Append(']');
                break;

            case JsonValueKind.String:
                AppendString(text, value.GetString()!);
                break;

            case JsonValueKind.Number:
                AppendNumber(text, value.GetDouble());
                break;

            default:
                text.Append(value.GetRawText());
                break;
        }
    }

    private static void AppendString(StringBuilder text, string value)
    {
        text.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\b':
                    text.Append("\\b");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\f':
                    text.Append("\\f");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case < ' ':
                    text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    break;
                default:
                    text.Append(c);
                    break;
            }
        }

        text.Append('"');
    }

    private static void AppendNumber(StringBuilder text, double number)
    {
        if (!double.IsFinite(number))
        {
            throw new FormatException("Non-finite numbers are not valid RFC 8785 JSON numbers.");
        }

        if (number == 0)
        {
            text.Append('0');
            return;
        }

        if (number < 0)
        {
            text.Append('-');
        }

        string shortest = Math.Abs(number).ToString("R", CultureInfo.InvariantCulture);
        int expIndex = shortest.IndexOf('E');
        if (expIndex < 0)
        {
            text.Append(shortest);
            return;
        }

        int exponent = int.Parse(shortest.AsSpan(expIndex + 1), CultureInfo.InvariantCulture);
        if (exponent is < -6 or >= 21)
        {
            text.Append(shortest, 0, expIndex)
                .Append(exponent < 0 ? "e" : "e+")
                .Append(exponent.ToString(CultureInfo.InvariantCulture));
            return;
        }

        string digits = shortest[..expIndex].Replace(".", string.Empty, StringComparison.Ordinal);
        if (exponent < 0)
        {
            text.Append("0.").Append('0', -1 - exponent).Append(digits);
        }
        else if (digits.Length > exponent + 1)
        {
            text.Append(digits, 0, exponent + 1)
                .Append('.')
                .Append(digits, exponent + 1, digits.Length - (exponent + 1));
        }
        else
        {
            text.Append(digits).Append('0', exponent + 1 - digits.Length);
        }
    }
}
