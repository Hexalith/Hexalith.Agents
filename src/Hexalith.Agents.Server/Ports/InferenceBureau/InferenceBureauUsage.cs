namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Corroborated metered usage and final USD charge, without vendor identifiers or raw evidence.</summary>
/// <param name="InputTokens">Billed input tokens.</param>
/// <param name="OutputTokens">Billed output tokens.</param>
/// <param name="ReasoningTokens">Billed reasoning tokens as reported by the Provider.</param>
/// <param name="CachedTokens">Billed cached input tokens as reported by the Provider.</param>
/// <param name="ChargeUsd">The final customer charge in USD.</param>
internal sealed record InferenceBureauUsage(
    int InputTokens,
    int OutputTokens,
    int ReasoningTokens,
    int CachedTokens,
    decimal ChargeUsd);
