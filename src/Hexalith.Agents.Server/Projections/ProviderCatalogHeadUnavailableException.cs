namespace Hexalith.Agents.Server.Projections;

/// <summary>Signals a failed head read that cannot be represented as pending projection truth.</summary>
internal sealed class ProviderCatalogHeadUnavailableException() : InvalidOperationException("ProviderCatalogHeadUnavailable")
{
}
