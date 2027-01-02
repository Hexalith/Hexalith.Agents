namespace Hexalith.Agents.Server.Tests;

using System.Security.Cryptography;

using Hexalith.Agents.Server.Application.Queries;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

/// <summary>
/// Shared EventStore domain-service <see cref="TestServer"/> fixture for <see cref="ProviderQueryEndpointPrerequisiteTests"/>.
/// Pre-starts the two distinct host topologies (with and without <see cref="IDomainServiceAdministratorVerifier"/>)
/// once per test class while isolating every per-test store, gateway, authority source, and verifier double.
/// </summary>
public sealed class ProviderQueryPrerequisiteFixture : IAsyncLifetime
{
    private readonly DelegatingReadModelStore _store = new();
    private readonly IEventStoreGatewayClient _gatewayProxy = Substitute.For<IEventStoreGatewayClient>();
    private readonly ICurrentHumanActorSource _actorsProxy = Substitute.For<ICurrentHumanActorSource>();
    private readonly ICurrentTenantAuthoritySource _tenantsProxy = Substitute.For<ICurrentTenantAuthoritySource>();
    private readonly IDomainServiceAdministratorVerifier _verifierProxy = Substitute.For<IDomainServiceAdministratorVerifier>();
    private readonly IAgentDependencyAvailability _availability = Substitute.For<IAgentDependencyAvailability>();

    private IEventStoreGatewayClient? _currentGateway;
    private ICurrentHumanActorSource? _currentActors;
    private ICurrentTenantAuthoritySource? _currentTenants;
    private IDomainServiceAdministratorVerifier? _currentVerifier;
    private WebApplication? _appWithVerifier;
    private WebApplication? _appWithoutVerifier;

    /// <summary>Gets the shared DAPR app channel token.</summary>
    internal const string ChannelToken = "local-provider-query-channel";

    /// <summary>Gets the shared JWT issuer.</summary>
    internal const string Issuer = "local-provider-query-issuer";

    /// <summary>Gets the per-fixture random symmetric JWT signing key.</summary>
    internal string SigningKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    /// <summary>Gets the shared route catalog authority.</summary>
    internal FixtureProviderQueryRouteCatalog Catalog { get; } = new();

    /// <summary>Gets the shared <see cref="IHttpContextAccessor"/>.</summary>
    internal IHttpContextAccessor Accessor { get; } = new HttpContextAccessor();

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
        _verifierProxy.IsCurrentGlobalAdministratorAsync(Arg.Any<DomainServiceAdministratorClaim>(), Arg.Any<CancellationToken>())
            .Returns(call => (_currentVerifier ?? throw new InvalidOperationException("No active verifier."))
                .IsCurrentGlobalAdministratorAsync(call.Arg<DomainServiceAdministratorClaim>(), call.Arg<CancellationToken>()));

        _appWithVerifier = await StartHostAsync(includeVerifier: true).ConfigureAwait(false);
        _appWithoutVerifier = await StartHostAsync(includeVerifier: false).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_appWithVerifier is not null)
        {
            await _appWithVerifier.DisposeAsync().ConfigureAwait(false);
            _appWithVerifier = null;
        }

        if (_appWithoutVerifier is not null)
        {
            await _appWithoutVerifier.DisposeAsync().ConfigureAwait(false);
            _appWithoutVerifier = null;
        }
    }

    /// <summary>Creates a fresh <see cref="HttpClient"/> for either the verified or missing-verifier host.</summary>
    /// <param name="includeVerifier">Whether to target the host with <see cref="IDomainServiceAdministratorVerifier"/> registered.</param>
    /// <returns>A new <see cref="HttpClient"/>.</returns>
    internal HttpClient CreateClient(bool includeVerifier)
    {
        WebApplication app = includeVerifier
            ? (_appWithVerifier ?? throw new InvalidOperationException("Fixture not initialized."))
            : (_appWithoutVerifier ?? throw new InvalidOperationException("Fixture not initialized."));
        return app.GetTestClient();
    }

    /// <summary>Binds per-test collaborators and returns a cleanup scope.</summary>
    /// <param name="store">The test read-model store.</param>
    /// <param name="gateway">The test gateway client double.</param>
    /// <param name="actors">The test human-actor authority double.</param>
    /// <param name="tenants">The test tenant-authority double.</param>
    /// <param name="verifier">The test global-administrator verifier double.</param>
    /// <returns>A scope that resets the active test doubles on disposal.</returns>
    internal IDisposable Bind(
        FakeReadModelStore store,
        IEventStoreGatewayClient gateway,
        ICurrentHumanActorSource actors,
        ICurrentTenantAuthoritySource tenants,
        IDomainServiceAdministratorVerifier verifier)
    {
        Clock.Now = new DateTimeOffset(2026, 10, 14, 10, 0, 0, TimeSpan.Zero);
        _store.Current = store;
        _currentGateway = gateway;
        _currentActors = actors;
        _currentTenants = tenants;
        _currentVerifier = verifier;

        return new FixtureResetScope(() =>
        {
            _store.Current = new FakeReadModelStore();
            _currentGateway = null;
            _currentActors = null;
            _currentTenants = null;
            _currentVerifier = null;
        });
    }

    private async Task<WebApplication> StartHostAsync(bool includeVerifier)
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
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
        });
        builder.AddEventStoreDomainService(typeof(AgentsAssemblyMarker).Assembly);
        builder.Services.AddSingleton<IRouteCatalogAuthority>(Catalog);
        builder.Services.Configure<RouteCatalogHostOptions>(options => options.Identity =
            new("agents", "agents", "local-query-inventory", "local-query-topology", "local-query-authentication"));
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddSingleton(Accessor);
        builder.Services.AddSingleton<IReadModelStore>(_store);
        builder.Services.AddSingleton<IReadModelBatchStore>(_store);
        builder.Services.AddSingleton(_gatewayProxy);
        builder.Services.AddSingleton<IAgentAdministrationContextProvider>(
            new HttpAgentAdministrationContextProvider(Accessor, _tenantsProxy, _actorsProxy, _availability, Clock));
        builder.Services.AddSingleton<ITenantAccessReader>(new ProjectedTenantAccessReader(_tenantsProxy, _availability, Clock, _actorsProxy));
        builder.Services.AddSingleton(Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = "statestore" }));
        builder.Services.AddTransient<IDomainQueryHandler, ListProviderCatalogEntriesQueryHandler>();
        builder.Services.AddTransient<IDomainQueryHandler, GetProviderCatalogEntryQueryHandler>();
        if (includeVerifier)
        {
            builder.Services.AddSingleton(_verifierProxy);
        }

        WebApplication app = builder.Build();
        app.UseEventStoreDomainService();
        await app.StartAsync().ConfigureAwait(false);
        return app;
    }
}
