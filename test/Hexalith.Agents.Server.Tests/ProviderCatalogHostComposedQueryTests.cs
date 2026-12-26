using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.Contracts.ProviderCatalog.Queries;
using Hexalith.Agents.Server.Composition;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.Agents.TenantProviderEnablement;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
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
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Story 5.25 (DW-21; R8, R9, R10, R14): exercises the EventStore domain-service <c>/query</c> HTTP endpoint using
/// default Agents domain-service host composition (<see cref="AgentDomainHostComposition"/> +
/// <see cref="EventStoreDomainServiceExtensions.UseEventStoreDomainService"/>) and the host-composed
/// <see cref="AgentsDomainServiceAdministratorVerifier"/>.
/// </summary>
public sealed class ProviderCatalogHostComposedQueryTests
{
    private const string Subject = "platform-operator-human";
    private const string TenantSubject = "tenant-admin-human";
    private const string ChannelToken = "local-dw21-host-query-channel";
    private const string Issuer = "local-dw21-host-query-issuer";
    private static readonly string _signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    [Theory]
    [InlineData(false, "valid")]
    [InlineData(true, "valid")]
    [InlineData(false, "default-unavailable-sources")]
    [InlineData(true, "default-unavailable-sources")]
    [InlineData(false, "throwing-actor-source")]
    [InlineData(true, "throwing-actor-source")]
    [InlineData(false, "throwing-tenant-source")]
    [InlineData(true, "throwing-tenant-source")]
    [InlineData(false, "null-global-admins")]
    [InlineData(true, "null-global-admins")]
    [InlineData(false, "revoked-operator")]
    [InlineData(true, "revoked-operator")]
    [InlineData(false, "non-admin-role")]
    [InlineData(true, "non-admin-role")]
    [InlineData(false, "unknown-human")]
    [InlineData(true, "unknown-human")]
    [InlineData(false, "workload-only-no-caller-authority")]
    [InlineData(true, "workload-only-no-caller-authority")]
    [InlineData(false, "missing-channel")]
    [InlineData(true, "missing-channel")]
    [InlineData(false, "wrong-workload")]
    [InlineData(true, "wrong-workload")]
    [InlineData(false, "wrong-operation")]
    [InlineData(true, "wrong-operation")]
    public async Task Default_host_composition_enforces_transport_auth_verifier_and_platform_operator_authority(
        bool detail,
        string scenario)
    {
        var clock = new Story54TimeProvider();
        var store = SeedCatalogStore();
        var gateway = CreateCurrentGateway(store);
        var catalog = new FixtureProviderQueryRouteCatalog();

        WebApplicationBuilder builder = CreateDefaultDomainHostBuilder(catalog, store, gateway, clock);

        if (scenario != "default-unavailable-sources")
        {
            var actors = Substitute.For<ICurrentHumanActorSource>();
            var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
            var availability = Substitute.For<IAgentDependencyAvailability>();

            actors.ReadAsync("system", Subject, Arg.Any<CancellationToken>()).Returns(_ =>
            {
                if (scenario == "throwing-actor-source")
                {
                    throw new InvalidOperationException("parties-actor-source-outage");
                }

                if (scenario == "unknown-human")
                {
                    return Task.FromResult<CurrentHumanActorEvidence?>(null);
                }

                return Task.FromResult<CurrentHumanActorEvidence?>(new CurrentHumanActorEvidence(
                    "system", Subject, "stable-operator", "human-party", 1, 1, clock.Now, clock.Now.AddSeconds(30)));
            });

            tenants.ReadAsync("system", true, Arg.Any<CancellationToken>()).Returns(_ =>
            {
                if (scenario == "throwing-tenant-source")
                {
                    throw new InvalidOperationException("tenants-authority-source-outage");
                }

                if (scenario == "null-global-admins")
                {
                    return Task.FromResult<TenantAuthorityEvidence?>(null);
                }

                string role = scenario == "non-admin-role"
                    ? HttpAgentAdministrationContextProvider.AgentsAdministratorRole
                    : HttpAgentAdministrationContextProvider.PlatformOperatorRole;
                return Task.FromResult<TenantAuthorityEvidence?>(new TenantAuthorityEvidence(
                    "system",
                    "global-administrators",
                    1,
                    clock.Now,
                    clock.Now.AddSeconds(30),
                    [new(1, "stable-operator", null, role, scenario != "revoked-operator")],
                    SourceAggregateId: "global-administrators"));
            });

            builder.Services.Replace(ServiceDescriptor.Singleton(actors));
            builder.Services.Replace(ServiceDescriptor.Singleton(tenants));
            builder.Services.Replace(ServiceDescriptor.Singleton(availability));
        }

        await using WebApplication app = builder.Build();
        app.UseEventStoreDomainService();
        // Verify default composition wired the Agents-owned administrator verifier.
        app.Services.GetRequiredService<IDomainServiceAdministratorVerifier>()
            .ShouldBeOfType<AgentsDomainServiceAdministratorVerifier>();
        await app.StartAsync(TestContext.Current.CancellationToken);

        object payload = detail
            ? new GetProviderCatalogEntryQuery("openai", "gpt-configured")
            : new ListProviderCatalogEntriesQuery(true);
        var query = new QueryEnvelope(
            "system",
            ProviderCatalogReadModelAddresses.Domain,
            ProviderCatalogIdentity.EntryId("openai", "gpt-configured"),
            detail ? GetProviderCatalogEntryQuery.QueryType : ListProviderCatalogEntriesQuery.QueryType,
            JsonSerializer.SerializeToUtf8Bytes(payload, payload.GetType()),
            "dw21-query-correlation",
            Subject,
            isGlobalAdmin: true)
        {
            OriginalActorId = scenario == "workload-only-no-caller-authority" ? null : Subject,
            CallerAuthority = scenario == "workload-only-no-caller-authority"
                ? null
                : new("authenticated-caller", [HttpAgentAdministrationContextProvider.PlatformOperatorRole], ["read_metadata"]),
        };

        using HttpRequestMessage request = BuildQueryRequest(query, catalog, scenario);
        using HttpClient client = app.GetTestClient();
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        bool expect401 = scenario is "missing-channel" or "wrong-workload";
        bool expect403 = scenario == "wrong-operation";
        bool expect503 = scenario is "default-unavailable-sources" or "throwing-actor-source" or "throwing-tenant-source" or "null-global-admins";

        response.StatusCode.ShouldBe(expect401 ? HttpStatusCode.Unauthorized
            : expect403 ? HttpStatusCode.Forbidden
            : expect503 ? HttpStatusCode.ServiceUnavailable
            : HttpStatusCode.OK);

        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (scenario != "valid")
        {
            body.ShouldNotContain("OpenAI Configured");
            body.ShouldNotContain("cfg-openai-configured");
            store.GetCount.ShouldBe(0);
            gateway.ReceivedCalls().ShouldBeEmpty();
        }

        if (response.StatusCode == HttpStatusCode.OK)
        {
            QueryResult queryResult = JsonSerializer.Deserialize<QueryResult>(body, WebJson()).ShouldNotBeNull();
            if (scenario == "workload-only-no-caller-authority")
            {
                // Workload identity without verified human binding is denied with zero disclosure.
                if (queryResult.Success)
                {
                    ProviderCatalogInspectionResult denied = JsonSerializer.Deserialize<ProviderCatalogInspectionResult>(
                        queryResult.PayloadBytes.ShouldNotBeNull(), WebEnumJson()).ShouldNotBeNull();
                    denied.Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
                    denied.Entries.ShouldBeEmpty();
                }
                else
                {
                    queryResult.ErrorMessage.ShouldBe("safe-denial");
                }
            }
            else
            {
                queryResult.Success.ShouldBeTrue();
                ProviderCatalogInspectionResult inspection = JsonSerializer.Deserialize<ProviderCatalogInspectionResult>(
                    queryResult.PayloadBytes.ShouldNotBeNull(), WebEnumJson()).ShouldNotBeNull();
                if (scenario == "valid")
                {
                    inspection.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
                    if (detail)
                    {
                        ProviderCatalogEntryView entry = inspection.Entries.ShouldHaveSingleItem();
                        entry.ConfigurationState.ShouldBe(ProviderConfigurationState.Configured);
                        entry.ConfigurationReferenceId.ShouldBe("cfg-openai-configured");
                    }
                    else
                    {
                        inspection.Entries.Count.ShouldBe(2);
                        inspection.Entries.ShouldContain(e => e.ModelId == "gpt-configured" && e.ConfigurationState == ProviderConfigurationState.Configured);
                        inspection.Entries.ShouldContain(e => e.ModelId == "gpt-unconfigured" && e.ConfigurationState == ProviderConfigurationState.NotConfigured);
                    }
                }
                else
                {
                    inspection.Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
                    inspection.Entries.ShouldBeEmpty();
                }
            }
        }
    }

    [Fact]
    public async Task Tenant_scoped_queries_filter_to_enabled_entries_report_platform_not_ready_and_hide_absent_vs_disabled_keys()
    {
        var clock = new Story54TimeProvider();
        var store = SeedCatalogStore();
        var tenantA = new TenantProviderEnablementReadModel { LastSequenceNumber = 2 };
        tenantA.State.Apply(new TenantProviderModelEnablementSet("tenant-a", "openai", "gpt-unconfigured", true, 1, "operator", null));
        tenantA.State.Apply(new TenantProviderModelEnablementSet("tenant-a", "openai", "gpt-configured", false, 2, "operator", null));
        store.Seed("statestore", TenantProviderEnablementReadModelAddresses.Detail("tenant-a"), tenantA);

        var gateway = CreateCurrentGateway(store);
        var catalog = new FixtureProviderQueryRouteCatalog("tenant-a");

        WebApplicationBuilder builder = CreateDefaultDomainHostBuilder(catalog, store, gateway, clock);
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync("tenant-a", TenantSubject, Arg.Any<CancellationToken>())
            .Returns(new CurrentHumanActorEvidence("tenant-a", TenantSubject, "stable-tenant-admin", "party-admin", 1, 1, clock.Now, clock.Now.AddSeconds(30)));
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        tenants.ReadAsync("tenant-a", false, Arg.Any<CancellationToken>())
            .Returns(new TenantAuthorityEvidence(
                "tenant-a",
                "tenants",
                2,
                clock.Now,
                clock.Now.AddSeconds(30),
                [
                    new(1, "tenant-a", null, "TenantActive", true),
                    new(2, "stable-tenant-admin", null, HttpAgentAdministrationContextProvider.AgentsAdministratorRole, true),
                ],
                SourceAggregateId: "tenant-a"));
        builder.Services.Replace(ServiceDescriptor.Singleton(actors));
        builder.Services.Replace(ServiceDescriptor.Singleton(tenants));
        builder.Services.Replace(ServiceDescriptor.Singleton(Substitute.For<IAgentDependencyAvailability>()));

        await using WebApplication app = builder.Build();
        app.UseEventStoreDomainService();
        await app.StartAsync(TestContext.Current.CancellationToken);
        using HttpClient client = app.GetTestClient();

        // 1. List returns ONLY the tenant-enabled entry, reports PlatformNotReady, and omits secret/config metadata.
        var listQuery = TenantQuery(new ListProviderCatalogEntriesQuery(true), ListProviderCatalogEntriesQuery.QueryType, "tenant-a");
        using HttpResponseMessage listResponse = await client.SendAsync(BuildQueryRequest(listQuery, catalog, "valid"), TestContext.Current.CancellationToken);
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        string listBody = await listResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        QueryResult listQueryResult = JsonSerializer.Deserialize<QueryResult>(listBody, WebJson()).ShouldNotBeNull();
        listQueryResult.Success.ShouldBeTrue();
        string rawListPayload = Encoding.UTF8.GetString(listQueryResult.PayloadBytes.ShouldNotBeNull());
        rawListPayload.ShouldNotContain("cfg-openai-unconfigured");
        rawListPayload.ShouldNotContain("cfg-openai-configured");
        rawListPayload.ShouldNotContain("gpt-configured");
        rawListPayload.ShouldNotContain("NotConfigured");

        TenantProviderCatalogInspectionResult listed = JsonSerializer.Deserialize<TenantProviderCatalogInspectionResult>(
            listQueryResult.PayloadBytes!, WebEnumJson()).ShouldNotBeNull();
        listed.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        TenantProviderCatalogEntryView visible = listed.Entries.ShouldHaveSingleItem();
        visible.ModelId.ShouldBe("gpt-unconfigured");
        visible.IsSelectableForNewActiveUse.ShouldBeFalse();
        visible.DataHandlingStatus.ShouldBe("PlatformNotReady");

        // 2. Detail queries for a non-enabled platform entry and a totally absent entry return identical EntryNotFound.
        var disabledKeyQuery = TenantQuery(new GetProviderCatalogEntryQuery("openai", "gpt-configured"), GetProviderCatalogEntryQuery.QueryType, "tenant-a");
        var absentKeyQuery = TenantQuery(new GetProviderCatalogEntryQuery("openai", "does-not-exist"), GetProviderCatalogEntryQuery.QueryType, "tenant-a");

        using HttpResponseMessage disabledResp = await client.SendAsync(BuildQueryRequest(disabledKeyQuery, catalog, "valid"), TestContext.Current.CancellationToken);
        using HttpResponseMessage absentResp = await client.SendAsync(BuildQueryRequest(absentKeyQuery, catalog, "valid"), TestContext.Current.CancellationToken);

        disabledResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        absentResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        QueryResult disabledResult = JsonSerializer.Deserialize<QueryResult>(
            await disabledResp.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), WebJson()).ShouldNotBeNull();
        QueryResult absentResult = JsonSerializer.Deserialize<QueryResult>(
            await absentResp.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), WebJson()).ShouldNotBeNull();

        disabledResult.Success.ShouldBeTrue();
        absentResult.Success.ShouldBeTrue();
        Encoding.UTF8.GetString(disabledResult.PayloadBytes.ShouldNotBeNull())
            .ShouldBe(Encoding.UTF8.GetString(absentResult.PayloadBytes.ShouldNotBeNull()));
        TenantProviderCatalogInspectionResult notFound = JsonSerializer.Deserialize<TenantProviderCatalogInspectionResult>(
            disabledResult.PayloadBytes!, WebEnumJson()).ShouldNotBeNull();
        notFound.Status.ShouldBe(ProviderCatalogInspectionStatus.EntryNotFound);
        notFound.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task Administrator_verifier_propagates_cancellation_when_authority_source_faults_after_cancellation()
    {
        using var cts = new CancellationTokenSource();
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync("system", Subject, Arg.Any<CancellationToken>())
            .Returns<Task<CurrentHumanActorEvidence?>>(_ =>
            {
                cts.Cancel();
                throw new InvalidOperationException("transport-aborted-after-cancel");
            });
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        var availability = Substitute.For<IAgentDependencyAvailability>();
        var verifier = new AgentsDomainServiceAdministratorVerifier(tenants, actors, availability, new Story54TimeProvider());
        var claim = new DomainServiceAdministratorClaim(
            TenantId: ProviderCatalogIdentity.PlatformTenantId,
            Domain: ProviderCatalogReadModelAddresses.Domain,
            UserId: Subject,
            CorrelationId: "dw21-cancel-correlation");

        await Should.ThrowAsync<OperationCanceledException>(() =>
            verifier.IsCurrentGlobalAdministratorAsync(claim, cts.Token));
    }

    private static WebApplicationBuilder CreateDefaultDomainHostBuilder(
        FixtureProviderQueryRouteCatalog catalog,
        FakeReadModelStore store,
        IEventStoreGatewayClient gateway,
        TimeProvider clock)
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
            ["Authentication:JwtBearer:SigningKey"] = _signingKey,
            ["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
        });
        builder.AddEventStoreDomainService(
            typeof(AgentsAssemblyMarker).Assembly,
            typeof(ServerAssemblyMarker).Assembly);
        AgentDomainHostComposition.Configure(builder);

        builder.Services.AddSingleton<IRouteCatalogAuthority>(catalog);
        builder.Services.Configure<RouteCatalogHostOptions>(options => options.Identity =
            new("agents", "agents", "local-query-inventory", "local-query-topology", "local-query-authentication"));
        builder.Services.Replace(ServiceDescriptor.Singleton(clock));
        builder.Services.Replace(ServiceDescriptor.Singleton<IReadModelStore>(store));
        builder.Services.Replace(ServiceDescriptor.Singleton<IReadModelBatchStore>(store));
        builder.Services.Replace(ServiceDescriptor.Singleton(gateway));
        return builder;
    }

    private static FakeReadModelStore SeedCatalogStore()
    {
        var store = new FakeReadModelStore();
        DateTimeOffset termsTime = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);
        var terms = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1, termsTime);
        store.Seed("statestore", ProviderCatalogReadModelAddresses.Detail("system"), new ProviderCatalogReadModel
        {
            CatalogId = "system",
            TenantId = "system",
            LastSequenceNumber = 2,
            StreamSequences = new()
            {
                [ProviderCatalogIdentity.EntryId("openai", "gpt-configured")] = 1,
                [ProviderCatalogIdentity.EntryId("openai", "gpt-unconfigured")] = 1,
            },
            Entries =
            [
                new("openai", "gpt-configured", "OpenAI Configured", ProviderModelStatus.Enabled, true, 128_000, 16_000,
                    new(30_000, 3), ProviderModelCapabilityFlags.Streaming, ProviderConfigurationState.Configured,
                    "cfg-openai-configured", true, 1, new("USD", 0.002m, 0.008m, 1), terms, null, [terms]),
                new("openai", "gpt-unconfigured", "OpenAI Unconfigured", ProviderModelStatus.Enabled, true, 128_000, 16_000,
                    new(30_000, 3), ProviderModelCapabilityFlags.Streaming, ProviderConfigurationState.NotConfigured,
                    "cfg-openai-unconfigured", false, 1, new("USD", 0.002m, 0.008m, 1), terms, null, [terms]),
            ],
        });
        return store;
    }

    private static IEventStoreGatewayClient CreateCurrentGateway(FakeReadModelStore store)
    {
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            StreamReadRequest request = call.Arg<StreamReadRequest>();
            long head = request.Domain == TenantProviderEnablementAggregate.Domain
                ? store.Snapshot<TenantProviderEnablementReadModel>("statestore",
                    TenantProviderEnablementReadModelAddresses.Detail(request.Tenant))?.LastSequenceNumber ?? 0
                : store.Snapshot<ProviderCatalogReadModel>("statestore",
                    ProviderCatalogReadModelAddresses.Detail("system"))?.StreamSequences.GetValueOrDefault(request.AggregateId ?? string.Empty) ?? 0;
            return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                new StreamReadMetadata(request.FromSequence, null, null, head, 0, false, null));
        });
        return gateway;
    }

    private static QueryEnvelope TenantQuery(object payload, string queryType, string tenantId)
        => new(
            tenantId,
            ProviderCatalogReadModelAddresses.Domain,
            tenantId,
            queryType,
            JsonSerializer.SerializeToUtf8Bytes(payload, payload.GetType()),
            "dw21-tenant-correlation",
            TenantSubject,
            isGlobalAdmin: false)
        {
            OriginalActorId = TenantSubject,
            CallerAuthority = new("authenticated-caller", [HttpAgentAdministrationContextProvider.AgentsAdministratorRole], ["read_metadata"]),
        };

    private static HttpRequestMessage BuildQueryRequest(
        QueryEnvelope query,
        FixtureProviderQueryRouteCatalog catalog,
        string scenario)
    {
        DateTime issued = DateTime.UtcNow;
        Dictionary<string, object> claims = scenario == "workload-only-no-caller-authority"
            ? new Dictionary<string, object>(StringComparer.Ordinal)
            : QueryCallerAuthorityBinding.Bind(query).ToDictionary(pair => pair.Key, pair => (object)pair.Value);
        claims[EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = scenario == "wrong-workload" ? "foreign-gateway" : "eventstore";
        claims[EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = scenario == "wrong-operation"
            ? EventStoreWorkloadOperations.DomainServiceProcess
            : EventStoreWorkloadOperations.DomainServiceQuery;
        string assertion = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = "agents",
            IssuedAt = issued,
            NotBefore = issued,
            Expires = issued.AddMinutes(2),
            Claims = claims,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_signingKey)), SecurityAlgorithms.HmacSha256),
        });

        var request = new HttpRequestMessage(HttpMethod.Post, "/query")
        {
            Content = JsonContent.Create(query),
        };
        if (scenario != "missing-channel")
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        }

        request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, assertion);
        request.Headers.Add(RouteCatalogInvocationHandler.RootHeader, catalog.Snapshot.RootDigest);
        request.Headers.Add(RouteCatalogInvocationHandler.EpochHeader, "1");
        return request;
    }

    private static JsonSerializerOptions WebJson() => new(JsonSerializerDefaults.Web);

    private static JsonSerializerOptions WebEnumJson() => new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
