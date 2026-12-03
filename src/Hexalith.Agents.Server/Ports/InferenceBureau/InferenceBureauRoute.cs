namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>The single immutable route and capability envelope provisioned for this adapter.</summary>
/// <param name="Model">The explicit vendor catalog model, never an alias.</param>
/// <param name="UpstreamProvider">The only allowed upstream Provider.</param>
/// <param name="CapabilityVersion">The authorized Agents capability version.</param>
/// <param name="PricingVersion">The authorized Agents pricing version, in USD.</param>
/// <param name="CurrentDataHandlingVersion">The current Agents data-handling version.</param>
/// <param name="ContextLimit">The maximum combined token count.</param>
/// <param name="OutputLimit">The maximum permitted output token reservation.</param>
/// <param name="RequestByteLimit">The maximum serialized request bytes.</param>
/// <param name="ChargeLimitUsd">The maximum authorized request charge, in USD.</param>
/// <param name="Timeout">The maximum initial dispatch duration.</param>
internal sealed record InferenceBureauRoute(
    string Model,
    string UpstreamProvider,
    ulong CapabilityVersion,
    ulong PricingVersion,
    ulong CurrentDataHandlingVersion,
    int ContextLimit,
    int OutputLimit,
    int RequestByteLimit,
    decimal ChargeLimitUsd,
    TimeSpan Timeout);
