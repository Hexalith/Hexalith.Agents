namespace Hexalith.Agents.Contracts.Security;

/// <summary>Closed reserved trust namespaces; clients cannot choose a new spelling to assert authority.</summary>
public static class AgentTrustedExtensionKeys
{
    /// <summary>Checks trust metadata case-insensitively before copying any public extensions.</summary>
    public static bool IsReserved(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        ReadOnlySpan<char> trimmed = key.AsSpan().Trim();
        return trimmed.IsEmpty
            || trimmed.StartsWith("actor:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("trust:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("security:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("replay:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("agent:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("approver:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("party:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("provider:", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("audit:", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith("Validation", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(":validation", StringComparison.OrdinalIgnoreCase);
    }
}
