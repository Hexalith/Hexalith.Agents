namespace Hexalith.Agents.Server.Tests;

using Hexalith.Agents.Client;

/// <summary>
/// Swappable <see cref="IAgentsClient"/> proxy enabling a single shared <see cref="Microsoft.AspNetCore.TestHost.TestServer"/>
/// to serve isolated per-test client doubles without rebuilding Minimal API endpoint delegates.
/// </summary>
internal sealed class DelegatingAgentsClient : IAgentsClient
{
    /// <summary>Gets or sets the active <see cref="IAgentsClient"/> for the current test.</summary>
    internal IAgentsClient Current { get; set; } = AgentsClient.Unavailable();

    /// <inheritdoc />
    public IProviderCatalogOperations ProviderCatalog => Current.ProviderCatalog;

    /// <inheritdoc />
    public IAgentAdministrationOperations AgentAdministration => Current.AgentAdministration;

    /// <inheritdoc />
    public IAgentInteractionOperations AgentInteractions => Current.AgentInteractions;

    /// <inheritdoc />
    public IProposalWorkflowOperations ProposalWorkflow => Current.ProposalWorkflow;

    /// <inheritdoc />
    public IAgentStatusOperations Status => Current.Status;

    /// <inheritdoc />
    public IAgentAuditOperations Audit => Current.Audit;
}
