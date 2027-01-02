namespace Hexalith.Agents.Server.Tests;

using Hexalith.Agents.Client;
using Hexalith.Agents.Server.Api;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

/// <summary>
/// Shared <see cref="TestServer"/> fixture for HTTP migration route tests in <see cref="ProviderCatalogMigrationTests"/>.
/// </summary>
public sealed class ProviderCatalogMigrationAppFixture : IAsyncLifetime
{
    private ProviderCatalogMigrationService? _currentMigration;
    private WebApplication? _app;

    /// <summary>Gets the running <see cref="TestServer"/>.</summary>
    internal TestServer Server => (_app ?? throw new InvalidOperationException("Fixture not initialized.")).GetTestServer();

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(Substitute.For<IAgentDependencyAvailability>());
        builder.Services.AddTransient(_ => _currentMigration ?? throw new InvalidOperationException("No active migration service bound."));
        builder.Services.AddSingleton(AgentsClient.Unavailable());

        WebApplication app = builder.Build();
        app.MapAgentsOperationEndpoints();
        await app.StartAsync().ConfigureAwait(false);
        _app = app;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync().ConfigureAwait(false);
            _app = null;
        }
    }

    /// <summary>Binds the active <see cref="ProviderCatalogMigrationService"/> for one test request.</summary>
    /// <param name="migration">The test-specific migration service instance.</param>
    /// <returns>A scope that clears the active binding when disposed.</returns>
    internal IDisposable UseMigration(ProviderCatalogMigrationService migration)
    {
        _currentMigration = migration;
        return new FixtureResetScope(() => _currentMigration = null);
    }
}
