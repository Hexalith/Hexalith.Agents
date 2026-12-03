namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>The safe verdict and only the provider-evidenced usage. Absent usage is never zero.</summary>
/// <param name="Outcome">The content-free verdict.</param>
/// <param name="Usage">The exact corroborated usage if known.</param>
internal sealed record InferenceBureauOutcomeResult(InferenceBureauOutcome Outcome, InferenceBureauUsage? Usage = null);
