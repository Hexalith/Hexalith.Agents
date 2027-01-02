namespace Hexalith.Agents.Server.Tests;

using Hexalith.Agents.Client;
using Hexalith.Agents.Server.Api;
using Hexalith.Agents.Server.Ports;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

/// <summary>
/// Shared <see cref="TestServer"/> fixture for <see cref="AgentsOperationEndpointsTests"/>.
/// Compiles the 110 Minimal API operation routes once per test class while isolating each test's <see cref="IAgentsClient"/>.
/// </summary>
public sealed class AgentsOperationEndpointsFixture : IAsyncLifetime
{
    private readonly DelegatingAgentsClient _client = new();
    private WebApplication? _app;

    /// <summary>Gets the running shared <see cref="WebApplication"/>.</summary>
    internal WebApplication App => _app ?? throw new InvalidOperationException("Fixture not initialized.");

    /// <summary>Gets the running <see cref="TestServer"/>.</summary>
    internal TestServer Server => App.GetTestServer();

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(Substitute.For<IAgentDependencyAvailability>());
        builder.Services.AddSingleton<IAgentsClient>(_client);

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

    /// <summary>Creates a fresh <see cref="HttpClient"/> bound to the shared <see cref="TestServer"/>.</summary>
    /// <returns>A new isolated <see cref="HttpClient"/>.</returns>
    internal HttpClient CreateClient() => Server.CreateClient();

    /// <summary>Binds the active <see cref="IAgentsClient"/> for the duration of a single test.</summary>
    /// <param name="client">The test-specific client double.</param>
    /// <returns>A scope that restores <see cref="AgentsClient.Unavailable()"/> when disposed.</returns>
    internal IDisposable UseClient(IAgentsClient client)
    {
        _client.Current = client;
        return new FixtureResetScope(() => _client.Current = AgentsClient.Unavailable());
    }
}
