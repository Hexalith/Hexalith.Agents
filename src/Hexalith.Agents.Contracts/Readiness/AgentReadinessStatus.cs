using System.Text.Json.Serialization;

namespace Hexalith.Agents.Contracts.Readiness;

/// <summary>AD-10 selected Provider observation and independent Agent conditions.</summary>
public sealed class AgentReadinessStatus
{
    /// <summary>Captures the server's conditions without deriving an Agent verdict from the Provider.</summary>
    public AgentReadinessStatus(ProviderReadinessResult provider, bool activeNotProvenCallable, bool stale, bool authorityUnresolved)
    {
        ArgumentNullException.ThrowIfNull(provider);
        Provider = provider;
        ActiveNotProvenCallable = activeNotProvenCallable;
        Stale = stale;
        AuthorityUnresolved = authorityUnresolved;
    }

    /// <summary>Gets the Agent's currently selected entry, including a scoped missing-entry observation.</summary>
    public ProviderReadinessResult Provider { get; }

    /// <summary>Gets a value indicating whether the lifecycle is active without proof of callability.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool ActiveNotProvenCallable { get; private init; }

    /// <summary>Gets a value indicating whether the Agent observation is stale.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool Stale { get; private init; }

    /// <summary>Gets a value indicating whether an authoritative check could not be resolved.</summary>
    [JsonInclude, JsonRequired, JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool AuthorityUnresolved { get; private init; }
}
