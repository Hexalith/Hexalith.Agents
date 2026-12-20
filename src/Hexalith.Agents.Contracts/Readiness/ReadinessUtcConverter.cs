using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Requires server instants to declare UTC independently of the reader's local time zone.</summary>
internal sealed class ReadinessUtcConverter : JsonConverter<DateTimeOffset>
{
    /// <inheritdoc />
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && reader.GetString() is { } text
            && (text.EndsWith('Z') || text.EndsWith("+00:00", StringComparison.Ordinal))
            && reader.TryGetDateTimeOffset(out DateTimeOffset instant))
        {
            return instant;
        }

        throw new JsonException("An explicit UTC timestamp ending in Z or +00:00 is required.");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToUniversalTime());
}
