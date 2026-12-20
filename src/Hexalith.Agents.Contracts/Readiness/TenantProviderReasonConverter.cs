using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.Agents.Contracts.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Recognizes the register spelling of ordinal 10 without publishing a secret-bearing member name.</summary>
internal sealed class TenantProviderReasonConverter : JsonConverter<ProviderReadinessReasonCode>
{
    private static readonly UnknownFallbackEnumConverter<ProviderReadinessReasonCode> _fallback = new();

    /// <inheritdoc />
    public override ProviderReadinessReasonCode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType == JsonTokenType.String
            && string.Equals(reader.GetString()?.Trim(), "SecretUnavailable", StringComparison.OrdinalIgnoreCase)
                ? ProviderReadinessReasonCode.PlatformAccessUnavailable
                : _fallback.Read(ref reader, typeToConvert, options);

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ProviderReadinessReasonCode value, JsonSerializerOptions options)
        => _fallback.Write(writer, value, options);
}
