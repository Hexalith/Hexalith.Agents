namespace Hexalith.Agents.Server.Tests;

using System.Security.Cryptography;

using Hexalith.Agents.Server.Composition;
using Hexalith.Agents.Server.Ports;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

/// <summary>
/// Shared default-composition EventStore domain-service fixture for <see cref="ProviderCatalogHostComposedQueryTests"/>.
/// Pre-starts the two distinct host topologies (unmodified default unavailable sources vs substituted authority sources)
/// while isolating per-test stores, gateways, and authority doubles.
/// </summary>
public sealed class ProviderCatalogHostComposedFixture : IAsyncLifetime
{
    private readonly DelegatingReadModelStore _store = new();
    private readonly IEventStoreGatewayClient _gatewayProxy = Substitute.For<IEventStoreGatewayClient>();
    private readonly ICurrentHumanActorSource _actorsProxy = Substitute.For<ICurrentHumanActorSource>();
    private readonly ICurrentTenantAuthoritySource _tenantsProxy = Substitute.For<ICurrentTenantAuthoritySource>();
    private readonly IAgentDependencyAvailability _availability = Substitute.For<IAgentDependencyAvailability>();

    private IEventStoreGatewayClient? _currentGateway;
    private ICurrentHumanActorSource? _currentActors;
    private ICurrentTenantAuthoritySource? _currentTenants;
    private WebApplication? _defaultUnavailableApp;
    private WebApplication? _substitutedSourcesApp;

    /// <summary>Gets the shared DAPR app channel token.</summary>
    internal const string ChannelToken = "local-dw21-host-query-channel";

    /// <summary>Gets the shared JWT issuer.</summary>
    internal const string Issuer = "local-dw21-host-query-issuer";

    /// <summary>Gets the per-fixture random symmetric JWT signing key.</summary>
    internal string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    /// <summary>Gets the shared route catalog authority.</summary>
    internal FixtureProviderQueryRouteCatalog Catalog { get; } = new();

    /// <summary>Gets the shared virtual clock reset before each test.</summary>
    internal Story54TimeProvider Clock { get; } = new();

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        _gatewayProxy.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => (_currentGateway ?? throw new InvalidOperationException("No active gateway."))
                .ReadStreamAsync(call.Arg<StreamReadRequest>(), call.Arg<CancellationToken>()));
        _actorsProxy.ReadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => (_currentActors ?? throw new InvalidOperationException("No active actor source."))
                .ReadAsync(call.ArgAt<string>(0), call.ArgAt<string>(1), call.Arg<CancellationToken>()));
        _tenantsProxy.ReadAsync(Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(call => (_currentTenants ?? throw new InvalidOperationException("No active tenant source."))
                .ReadAsync(call.ArgAt<string>(0), call.ArgAt<bool>(1), call.Arg<CancellationToken>()));

        _defaultUnavailableApp = await StartHostAsync(substituteAuthoritySources: false).ConfigureAwait(false);
        _substitutedSourcesApp = await StartHostAsync(substituteAuthoritySources: true).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_defaultUnavailableApp is not null)
        {
            await _defaultUnavailableApp.DisposeAsync().ConfigureAwait(false);
            _defaultUnavailableApp = null;
        }

        if (_substitutedSourcesApp is not null)
        {
            await _substitutedSourcesApp.DisposeAsync().ConfigureAwait(false);
            _substitutedSourcesApp = null;
        }
    }

    /// <summary>Gets the requested pre-started host application.</summary>
    /// <param name="defaultUnavailableSources">Whether to use the unmodified default-unavailable authority host.</param>
    /// <returns>The running <see cref="WebApplication"/>.</returns>
    internal WebApplication GetApp(bool defaultUnavailableSources)
        => defaultUnavailableSources
            ? (_defaultUnavailableApp ?? throw new InvalidOperationException("Fixture not initialized."))
            : (_substitutedSourcesApp ?? throw new InvalidOperationException("Fixture not initialized."));

    /// <summary>Binds per-test collaborators and returns a cleanup scope.</summary>
    /// <param name="store">The test read-model store.</param>
    /// <param name="gateway">The test gateway client double.</param>
    /// <param name="actors">The optional test human-actor authority double.</param>
    /// <param name="tenants">The optional test tenant-authority double.</param>
    /// <returns>A scope that resets the active test doubles on disposal.</returns>
    internal IDisposable Bind(
        FakeReadModelStore store,
        IEventStoreGatewayClient gateway,
        ICurrentHumanActorSource? actors,
        ICurrentTenantAuthoritySource? tenants)
    {
        Clock.Now = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.Zero);
        _store.Current = store;
        _currentGateway = gateway;
        _currentActors = actors;
        _currentTenants = tenants;

        return new FixtureResetScope(() =>
        {
            _store.Current = new FakeReadModelStore();
            _currentGateway = null;
            _currentActors = null;
            _currentTenants = null;
        });
    }

    private async Task<WebApplication> StartHostAsync(bool substituteAuthoritySources)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
            ["EventStore:DomainService:AppId"] = "agents",
            ["Authentication:JwtBearer:Issuer"] = Issuer,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:SigningKey"] = SigningKey,
            ["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
        });
        builder.AddEventStoreDomainService(
            typeof(AgentsAssemblyMarker).Assembly,
            typeof(ServerAssemblyMarker).Assembly);
        AgentDomainHostComposition.Configure(builder);

        builder.Services.AddSingleton<IRouteCatalogAuthority>(Catalog);
        builder.Services.Configure<RouteCatalogHostOptions>(options => options.Identity =
            new("agents", "agents", "local-query-inventory", "local-query-topology", "local-query-authentication"));
        builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
        builder.Services.Replace(ServiceDescriptor.Singleton<IReadModelStore>(_store));
        builder.Services.Replace(ServiceDescriptor.Singleton<IReadModelBatchStore>(_store));
        builder.Services.Replace(ServiceDescriptor.Singleton(_gatewayProxy));

        if (substituteAuthoritySources)
        {
            builder.Services.Replace(ServiceDescriptor.Singleton(_actorsProxy));
            builder.Services.Replace(ServiceDescriptor.Singleton(_tenantsProxy));
            builder.Services.Replace(ServiceDescriptor.Singleton(_availability));
        }

        WebApplication app = builder.Build();
        app.UseEventStoreDomainService();
        await app.StartAsync().ConfigureAwait(false);
        return app;
    }
}
