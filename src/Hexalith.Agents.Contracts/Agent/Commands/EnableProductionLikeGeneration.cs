namespace Hexalith.Agents.Contracts.Agent.Commands;

/// <summary>
/// Requests enabling production-like generation for an existing Agent (<c>hexa</c>) (Story 4.4 AC1, AC4; FR-28).
/// Enablement evaluates the launch-readiness gate (Content Safety Policy + Context Policy + launch metrics + per-mode
/// latency targets + cost-control posture + resolved audit governance + attested payload protection). On any blocker the command is rejected with
/// the specific launch-readiness blockers and generation stays disabled — a blocked enablement is never success
/// (fail-closed; AD-12). The Agent identifier comes from the command envelope.
/// </summary>
/// <remarks>
/// This is the higher, distinct gate above the baseline <c>ActivateAgent</c> activation (dev/staging): launch
/// readiness gates production-like generation. Recorded setup and audit governance cannot establish FR-34
/// protection. This command accepts no caller-supplied attestation or release decision.
/// </remarks>
public record EnableProductionLikeGeneration();
