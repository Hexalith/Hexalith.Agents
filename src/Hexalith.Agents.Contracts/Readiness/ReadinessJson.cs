using System.Text.Json;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>Reads untrusted readiness JSON with duplicate detection across default and Web property names.</summary>
public static class ReadinessJson
{
    private static readonly JsonSerializerOptions _options = new()
    {
        AllowDuplicateProperties = false,
        PropertyNameCaseInsensitive = true,
        Converters = { new ReadinessUtcConverter() },
    };

    /// <summary>Reads a tenant inspection from the original JSON, including all nested evidence.</summary>
    public static AgentReadinessResult ReadAgent(string json)
        => JsonSerializer.Deserialize<AgentReadinessResult>(json, _options)
            ?? throw new JsonException("An Agent readiness result is required.");

    /// <summary>Reads a tenant-safe Provider result from the original JSON.</summary>
    public static ProviderReadinessResult ReadProvider(string json)
        => JsonSerializer.Deserialize<ProviderReadinessResult>(json, _options)
            ?? throw new JsonException("A Provider readiness result is required.");
}
