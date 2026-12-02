using System.Security.Claims;
using System.Text.Json;

using Hexalith.Agents.Contracts.Agent.Queries;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.Contracts.ProviderCatalog.Queries;
using Hexalith.Agents.Server.Application.Queries;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>Proves the SDK-bound caller is required before setup and catalog query authority is read.</summary>
public sealed class SetupAndCatalogQueryOriginTests
{
    private const string Subject = "human-subject";
    private const string DisplayName = "protected-setup-name";
    private const string DisplayLabel = "protected-provider-name";

    /// <summary>Gets originating identity cases for both setup queries and both catalog query scopes.</summary>
    public static IEnumerable<object[]> Origins()
    {
        foreach (string route in new[] { "setup-status", "setup-configuration", "tenant-list", "tenant-detail", "platform-list", "platform-detail" })
        {
            foreach (string origin in new[] { "verified-gateway", "delegated-owner", "human", "bound-owner", "delegated-without-origin",
                         "unbound-workload", "missing-context", "foreign-subject", "foreign-tenant" })
            {
                if (origin != "foreign-tenant" || !route.StartsWith("platform-", StringComparison.Ordinal))
                {
                    yield return [route, origin];
                }
            }
        }
    }

    /// <summary>Rejects missing, workload-only or mismatched identities with zero authority or model reads.</summary>
    [Theory]
    [MemberData(nameof(Origins))]
    public async Task AuthorizesTheActualOriginBeforeReadingAnyEvidence(string route, string origin)
    {
        ArgumentNullException.ThrowIfNull(route);
        bool setup = route.StartsWith("setup-", StringComparison.Ordinal);
        bool platform = route.StartsWith("platform-", StringComparison.Ordinal);
        string targetTenant = platform ? ProviderCatalogIdentity.PlatformTenantId : "tenant-a";
        string entryId = ProviderCatalogIdentity.EntryId("provider", "model");
        string type = route switch
        {
            "setup-status" => GetAgentStatusQuery.QueryType,
            "setup-configuration" => GetAgentConfigurationQuery.QueryType,
            "platform-detail" or "tenant-detail" => GetProviderCatalogEntryQuery.QueryType,
            _ => ListProviderCatalogEntriesQuery.QueryType,
        };
        byte[] payload = route.EndsWith("-detail", StringComparison.Ordinal)
            ? JsonSerializer.SerializeToUtf8Bytes(new GetProviderCatalogEntryQuery("provider", "model"))
            : [];
        QueryEnvelope query = new(targetTenant, setup ? AgentSetupReadModelAddresses.Domain : ProviderCatalogReadModelAddresses.Domain,
            setup ? "hexa" : entryId, type, payload, "correlation", Subject,
            isGlobalAdmin: platform);

        QueryCallerAuthority? authority = origin switch
        {
            "verified-gateway" => new("authenticated-caller", [], []),
            "delegated-owner" => new("delegated-owner-query", [], [])
            {
                OriginatingContext = new(Subject, null, false, null, ["read"], ["gateway"]),
            },
            "delegated-without-origin" => new("delegated-owner-query", [], []),
            "bound-owner" => new("bound-owner-query", [], []),
            _ => null,
        };
        string transportSubject = authority is not null || origin == "foreign-subject" ? "another-subject" : Subject;
        string transportTenant = authority is not null || origin == "foreign-tenant" ? "another-tenant" : targetTenant;
        List<Claim> claims = [new("sub", transportSubject), new("tenantId", transportTenant)];
        if (authority is not null || origin == "unbound-workload")
        {
            claims.Add(new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"));
            claims.Add(new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery));
        }

        if (authority is not null)
        {
            query = query with { OriginalActorId = Subject, CallerAuthority = authority, IsDelegated = origin != "verified-gateway" };
            claims.AddRange(QueryCallerAuthorityBinding.Bind(query).Select(static pair => new Claim(pair.Key, pair.Value)));
        }

        var accessor = new HttpContextAccessor
        {
            HttpContext = origin == "missing-context" ? null : new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "authenticated")),
            },
        };
        var clock = new Story54TimeProvider();
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync(targetTenant, Subject, Arg.Any<CancellationToken>()).Returns(
            new CurrentHumanActorEvidence(targetTenant, Subject, "stable-actor", "human-party", 1, 1, clock.Now, clock.Now.AddMinutes(1)));
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        TenantAuthorityEvent[] events = platform
            ? [new(1, "stable-actor", null, HttpAgentAdministrationContextProvider.PlatformOperatorRole, true)]
            : [new(1, string.Empty, null, "TenantActive", true), new(2, "stable-actor", null, HttpAgentAdministrationContextProvider.AgentsAdministratorRole, true)];
        tenants.ReadAsync(targetTenant, platform, Arg.Any<CancellationToken>()).Returns(
            new TenantAuthorityEvidence(targetTenant, platform ? "global-administrators" : "tenants", events.Length,
                clock.Now, clock.Now.AddMinutes(1), events, SourceAggregateId: platform ? "global-administrators" : targetTenant));
        var availability = Substitute.For<IAgentDependencyAvailability>();
        var store = new FakeReadModelStore();
        store.Seed("statestore", AgentSetupReadModelAddresses.Detail(targetTenant, "hexa"), new AgentSetupReadModel
        {
            IsCreated = true,
            TenantId = targetTenant,
            AgentId = "hexa",
            DisplayName = DisplayName,
            ConfigurationVersion = 1,
        });
        store.Seed("statestore", ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId),
            new ProviderCatalogReadModel
            {
                CatalogId = ProviderCatalogIdentity.PlatformTenantId,
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                LastSequenceNumber = 1,
                StreamSequences = new() { [entryId] = 1 },
                Entries = [new("provider", "model", DisplayLabel, ProviderModelStatus.Enabled, true, 1000, 500,
                    new(30000, 3), ProviderModelCapabilityFlags.Streaming, ProviderConfigurationState.Configured, "cfg-ref", true, 1,
                    new("USD", 0.002m, 0.008m, 1), new(30, false, ["EU"], "terms-v1", 1))],
            });
        var enablement = new TenantProviderEnablementReadModel { LastSequenceNumber = 1 };
        enablement.State.Apply(new TenantProviderModelEnablementSet(targetTenant, "provider", "model", true, 1, Subject, null));
        store.Seed("statestore", TenantProviderEnablementReadModelAddresses.Detail(targetTenant), enablement);
        var gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var request = call.Arg<StreamReadRequest>();
            return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                new StreamReadMetadata(request.FromSequence, null, null, 1, 0, false, null));
        });
        var services = new ServiceCollection()
            .AddSingleton<IHttpContextAccessor>(accessor)
            .AddSingleton<TimeProvider>(clock)
            .AddSingleton<IAgentAdministrationContextProvider>(new HttpAgentAdministrationContextProvider(accessor, tenants, actors, availability, clock))
            .AddSingleton<ITenantAccessReader>(new ProjectedTenantAccessReader(tenants, availability, clock, actors))
            .AddSingleton<IReadModelStore>(store)
            .AddSingleton(gateway)
            .AddSingleton(Options.Create(new AgentSetupReadModelOptions { StateStoreName = "statestore" }))
            .AddSingleton(Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = "statestore" }))
            .AddTransient<IDomainQueryHandler, GetAgentStatusQueryHandler>()
            .AddTransient<IDomainQueryHandler, GetAgentConfigurationQueryHandler>()
            .AddTransient<IDomainQueryHandler, ListProviderCatalogEntriesQueryHandler>()
            .AddTransient<IDomainQueryHandler, GetProviderCatalogEntryQueryHandler>();
        await using ServiceProvider provider = services.BuildServiceProvider();

        QueryResult result = await DomainQueryDispatcher.ExecuteAsync(provider, query, CancellationToken.None);

        bool allowed = origin is "verified-gateway" or "delegated-owner" or "human";
        result.Success.ShouldBeTrue();
        JsonElement body = result.GetPayload();
        VerifiedQueryCaller.Get(accessor.HttpContext).ShouldBeNull();
        if (!allowed)
        {
            body.GetProperty("status").GetString().ShouldBe("NotAuthorized");
            body.GetRawText().ShouldNotContain(DisplayName);
            body.GetRawText().ShouldNotContain(DisplayLabel);
            availability.ReceivedCalls().ShouldBeEmpty();
            actors.ReceivedCalls().ShouldBeEmpty();
            tenants.ReceivedCalls().ShouldBeEmpty();
            store.GetCount.ShouldBe(0);
            gateway.ReceivedCalls().ShouldBeEmpty();
            return;
        }

        body.GetProperty("status").GetString().ShouldBe("Success");
        body.GetRawText().ShouldContain(setup ? DisplayName : DisplayLabel);

        int authorityReads = setup ? 2 : 1;
        _ = await actors.Received(authorityReads).ReadAsync(targetTenant, Subject, Arg.Any<CancellationToken>());
        _ = await tenants.Received(authorityReads).ReadAsync(targetTenant, platform, Arg.Any<CancellationToken>());
        store.GetCount.ShouldBe(setup || platform ? 1 : 2);
    }
}
