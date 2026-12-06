using System.Text.Json;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Queries;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Application.Queries;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>Local setup cancellation boundaries; substituted ports establish no external availability.</summary>
public sealed class SetupReadCancellationAdmissionTests
{
    private const string TenantId = "tenant-a";
    private const string AgentId = "hexa";
    private readonly IReadModelStore _store = Substitute.For<IReadModelStore>();
    private readonly ITenantAccessReader _tenantAccess = Substitute.For<ITenantAccessReader>();
    private readonly IAgentAdministrationContextProvider _context = Substitute.For<IAgentAdministrationContextProvider>();
    private readonly IApproverPolicyResolver _approvers = Substitute.For<IApproverPolicyResolver>();

    /// <summary>Gets every setup API/query and cancellation boundary shared by both entry points.</summary>
    public static TheoryData<bool, string> CancellationCases
    {
        get
        {
            var cases = new TheoryData<bool, string>();
            foreach (bool status in new[] { true, false })
            {
                foreach (string boundary in new[] { "before", "authority", "denied-authority", "store", "store-no-policy", "approver", "approver-failure" })
                {
                    cases.Add(status, boundary);
                }
            }

            return cases;
        }
    }

    /// <summary>Cancelled setup queries stop before protected downstream reads or rendering.</summary>
    [Theory]
    [MemberData(nameof(CancellationCases))]
    public async Task QueryCancellationStopsBeforeFurtherReadsOrRendering(bool statusQuery, string boundary)
    {
        using var cancellation = new CancellationTokenSource();
        Configure(boundary, cancellation);
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            statusQuery ? GetAgentStatusQuery.QueryType : GetAgentConfigurationQuery.QueryType, [], "correlation", "subject");

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(
            () => handler.ExecuteAsync(query, cancellation.Token));

        error.CancellationToken.ShouldBe(cancellation.Token);
        AssertNoLaterReads(boundary);
        if (boundary == "before")
        {
            _tenantAccess.ReceivedCalls().ShouldBeEmpty();
        }
    }

    /// <summary>Cancellation during authenticated identity extraction stops before authority lookup.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QueryIdentityCancellationStopsBeforeAuthorityLookup(bool statusQuery)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        _context.GetQueryContext().Returns(_ =>
        {
            cancellation.Cancel();
            return new AgentAdministrationContext(TenantId, "subject", false);
        });
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            handler.QueryType, [], "correlation", "subject");

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(
            () => handler.ExecuteAsync(query, cancellation.Token));

        error.CancellationToken.ShouldBe(cancellation.Token);
        await _context.DidNotReceive().GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>());
        _tenantAccess.ReceivedCalls().ShouldBeEmpty();
        _store.ReceivedCalls().ShouldBeEmpty();
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Foreign current-authority cancellation denies the query before any protected reads.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task ForeignCurrentAuthorityProviderCancellationDeniesBeforeProtectedReads(bool statusQuery, bool synchronousFailure)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        var error = new OperationCanceledException("provider-cancelled");
        _context.GetContextAsync(false, Arg.Any<CancellationToken>())
            .Returns<ValueTask<AgentAdministrationContext>>(_ => synchronousFailure
                ? throw error
                : new ValueTask<AgentAdministrationContext>(Task.FromException<AgentAdministrationContext>(error)));
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            handler.QueryType, [], "correlation", "subject");

        QueryResult execution = await handler.ExecuteAsync(query, cancellation.Token);

        AssertSafeFailure(execution, AgentInspectionStatus.NotAuthorized, error.Message);
        cancellation.IsCancellationRequested.ShouldBeFalse();
        _tenantAccess.ReceivedCalls().ShouldBeEmpty();
        _store.ReceivedCalls().ShouldBeEmpty();
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Cancellation while awaiting authority wins over late grants, denials and infrastructure faults.</summary>
    [Theory]
    [InlineData(true, "grant")]
    [InlineData(false, "grant")]
    [InlineData(true, "deny")]
    [InlineData(false, "deny")]
    [InlineData(true, "failure")]
    [InlineData(false, "failure")]
    public async Task CancellationDuringPendingAuthorityStopsBeforeProtectedReads(bool statusQuery, string completion)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        TaskCompletionSource<AgentAdministrationContext> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _context.GetContextAsync(false, Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<AgentAdministrationContext>(pending.Task));
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            handler.QueryType, [], "correlation", "subject");

        Task<QueryResult> execution = handler.ExecuteAsync(query, cancellation.Token);
        execution.IsCompleted.ShouldBeFalse();
        cancellation.Cancel();
        if (completion == "failure")
        {
            pending.SetException(new InvalidOperationException("late-authority-details"));
        }
        else
        {
            pending.SetResult(new AgentAdministrationContext(TenantId, "stable-actor", completion == "grant"));
        }

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(() => execution);

        error.CancellationToken.ShouldBe(cancellation.Token);
        _tenantAccess.ReceivedCalls().ShouldBeEmpty();
        _store.ReceivedCalls().ShouldBeEmpty();
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Cancelled direct setup reads stop before protected downstream reads or rendering.</summary>
    [Theory]
    [MemberData(nameof(CancellationCases))]
    public async Task DirectCancellationStopsBeforeFurtherReadsOrRendering(bool statusRead, string boundary)
    {
        using var cancellation = new CancellationTokenSource();
        Configure(boundary, cancellation);
        EventStoreAgentAdministrationOperations operations = Operations();

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            if (statusRead)
            {
                await operations.GetStatusAsync(AgentId, cancellationToken: cancellation.Token);
            }
            else
            {
                await operations.GetConfigurationAsync(AgentId, cancellationToken: cancellation.Token);
            }
        });

        error.CancellationToken.ShouldBe(cancellation.Token);
        AssertNoLaterReads(boundary);
        if (boundary == "before")
        {
            _context.ReceivedCalls().ShouldBeEmpty();
        }
    }

    /// <summary>Foreign projection cancellation returns no setup and never reaches the resolver.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task ForeignStoreCancellationReturnsUnavailableWithoutSetup(bool statusQuery, bool synchronousFailure)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        var error = new OperationCanceledException("provider-cancelled");
        _store.GetAsync<AgentSetupReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<AgentSetupReadModel>>>(_ => synchronousFailure
                ? throw error
                : Task.FromException<ReadModelEntry<AgentSetupReadModel>>(error));
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            statusQuery ? GetAgentStatusQuery.QueryType : GetAgentConfigurationQuery.QueryType, [], "correlation", "subject");

        QueryResult execution = await handler.ExecuteAsync(query, cancellation.Token);

        AssertSafeFailure(execution, AgentInspectionStatus.Unavailable, error.Message);
        cancellation.IsCancellationRequested.ShouldBeFalse();
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Expiry during a foreign store or resolver cancellation denies instead of releasing even verified setup.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetainedAuthorityExpiryOverridesForeignCancellation(bool duringStore)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        var clock = new Story54TimeProvider();
        var deadline = clock.Now.AddMinutes(1);
        _tenantAccess.ReadAsync(TenantId, "subject", string.Empty, cancellation.Token)
            .Returns(clock.CreateTenantGrant(TenantId, "subject", "actor"));
        var failure = new OperationCanceledException("private-dependency-fault");
        if (duringStore)
        {
            _store.GetAsync<AgentSetupReadModel>(Arg.Any<string>(), Arg.Any<string>(), cancellation.Token)
                .Returns<Task<ReadModelEntry<AgentSetupReadModel>>>(_ =>
                {
                    clock.Now = deadline;
                    return Task.FromException<ReadModelEntry<AgentSetupReadModel>>(failure);
                });
        }
        else
        {
            _approvers.ResolveAsync(TenantId, Arg.Any<AgentApproverPolicy>(), cancellation.Token)
                .Returns<Task<ApproverPolicyResolutionResult>>(_ =>
                {
                    clock.Now = deadline;
                    return Task.FromException<ApproverPolicyResolutionResult>(failure);
                });
        }

        var handler = new GetAgentConfigurationQueryHandler(_store, Options.Create(new AgentSetupReadModelOptions()),
            _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            handler.QueryType, [], "correlation", "subject");
        QueryResult result = await handler.ExecuteAsync(query, cancellation.Token);

        AssertSafeFailure(result, AgentInspectionStatus.NotAuthorized, failure.Message);
        await _approvers.Received(duringStore ? 0 : 1)
            .ResolveAsync(TenantId, Arg.Any<AgentApproverPolicy>(), cancellation.Token);
        cancellation.IsCancellationRequested.ShouldBeFalse();
    }

    /// <summary>Foreign enrichment cancellation cannot create a valid basis, but verified setup remains readable.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForeignApproverCancellationKeepsVerifiedSetupWithUnavailableBasis(bool direct)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        var failure = new OperationCanceledException("private-approver-fault");
        _approvers.ResolveAsync(TenantId, Arg.Any<AgentApproverPolicy>(), cancellation.Token)
            .Returns(Task.FromException<ApproverPolicyResolutionResult>(failure));
        if (direct)
        {
            AgentSetupResult setup = (await Operations().GetConfigurationAsync(AgentId, cancellationToken: cancellation.Token))
                .Value.ShouldNotBeNull();
            setup.Status.ShouldBe(AgentInspectionStatus.Success);
            setup.Setup.ShouldNotBeNull().Agent.ApproverPolicyBasis.ShouldHaveSingleItem().Status
                .ShouldBe(ApproverPolicyValidationStatus.Unavailable);
            JsonSerializer.Serialize(setup).ShouldNotContain(failure.Message);
            return;
        }

        var handler = new GetAgentConfigurationQueryHandler(_store, Options.Create(new AgentSetupReadModelOptions()),
            _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            handler.QueryType, [], "correlation", "subject");
        QueryResult result = await handler.ExecuteAsync(query, cancellation.Token);

        using JsonDocument payload = JsonDocument.Parse(result.PayloadBytes.ShouldNotBeNull());
        payload.RootElement.GetProperty("status").GetString().ShouldBe(nameof(AgentInspectionStatus.Success));
        JsonElement agent = payload.RootElement.GetProperty("setup").GetProperty("agent");
        agent.GetProperty("displayName").GetString().ShouldBe("protected-setup-label");
        agent.GetProperty("approverPolicyBasis").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("status").GetString().ShouldBe(nameof(ApproverPolicyValidationStatus.Unavailable));
        payload.RootElement.GetRawText().ShouldNotContain(failure.Message);
        cancellation.IsCancellationRequested.ShouldBeFalse();
    }

    /// <summary>Cancellation while awaiting a store read wins over its later infrastructure fault.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationDuringPendingReadWinsOverLaterStoreFault(bool statusQuery)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("none", cancellation);
        TaskCompletionSource<ReadModelEntry<AgentSetupReadModel>> pendingRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _store.GetAsync<AgentSetupReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(pendingRead.Task);
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            statusQuery ? GetAgentStatusQuery.QueryType : GetAgentConfigurationQuery.QueryType, [], "correlation", "subject");

        Task<QueryResult> execution = handler.ExecuteAsync(query, cancellation.Token);
        execution.IsCompleted.ShouldBeFalse();
        cancellation.Cancel();
        pendingRead.SetException(new InvalidOperationException("late-store-details"));

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(() => execution);

        error.CancellationToken.ShouldBe(cancellation.Token);
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Read failure translation must not turn cancellation into a returned API result.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task QueryReadFailureCannotSwallowCancellation(bool statusQuery)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("store-failure", cancellation);
        var options = Options.Create(new AgentSetupReadModelOptions());
        AgentSetupQueryHandlerBase handler = statusQuery
            ? new GetAgentStatusQueryHandler(_store, options, _tenantAccess, _approvers, _context)
            : new GetAgentConfigurationQueryHandler(_store, options, _tenantAccess, _approvers, _context);
        var query = new QueryEnvelope(TenantId, AgentSetupReadModelAddresses.Domain, AgentId,
            statusQuery ? GetAgentStatusQuery.QueryType : GetAgentConfigurationQuery.QueryType, [], "correlation", "subject");

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(
            () => handler.ExecuteAsync(query, cancellation.Token));

        error.CancellationToken.ShouldBe(cancellation.Token);
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Read failure translation must not turn cancellation into a returned API result.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DirectReadFailureCannotSwallowCancellation(bool statusRead)
    {
        using var cancellation = new CancellationTokenSource();
        Configure("store-failure", cancellation);
        EventStoreAgentAdministrationOperations operations = Operations();

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            if (statusRead)
            {
                await operations.GetStatusAsync(AgentId, cancellationToken: cancellation.Token);
            }
            else
            {
                await operations.GetConfigurationAsync(AgentId, cancellationToken: cancellation.Token);
            }
        });

        error.CancellationToken.ShouldBe(cancellation.Token);
        _approvers.ReceivedCalls().ShouldBeEmpty();
    }

    private static void AssertSafeFailure(QueryResult result, AgentInspectionStatus expected, string privateDetails)
    {
        using JsonDocument payload = JsonDocument.Parse(result.PayloadBytes.ShouldNotBeNull());
        payload.RootElement.GetProperty("status").GetString().ShouldBe(expected.ToString());
        payload.RootElement.GetProperty("setup").ValueKind.ShouldBe(JsonValueKind.Null);
        payload.RootElement.GetRawText().ShouldNotContain(privateDetails);
        payload.RootElement.GetRawText().ShouldNotContain("protected-setup-label");
    }

    private void Configure(string boundary, CancellationTokenSource cancellation)
    {
        var configured = new ApproverPolicySource(ApproverPolicySourceKind.PredefinedParty, "approver-party", null);
        _tenantAccess.ReadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (boundary is "authority" or "denied-authority")
                {
                    cancellation.Cancel();
                }

                return boundary == "denied-authority"
                    ? new TenantAccessReadResult(AgentInteractionGateOutcome.Unauthorized, IsFresh: true)
                    : new Story54TimeProvider().CreateTenantGrant(TenantId, "subject", "actor");
            });
        _context.GetQueryContext().Returns(new AgentAdministrationContext(TenantId, "subject", false));
        _context.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (boundary is "authority" or "denied-authority")
            {
                cancellation.Cancel();
            }

            return new AgentAdministrationContext(TenantId, "actor", boundary != "denied-authority");
        });
        _store.GetAsync<AgentSetupReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (boundary is "store" or "store-no-policy" or "store-failure")
                {
                    cancellation.Cancel();
                }

                return boundary == "store-failure"
                    ? Task.FromException<ReadModelEntry<AgentSetupReadModel>>(new InvalidOperationException("unavailable-read-fixture"))
                    : Task.FromResult(new ReadModelEntry<AgentSetupReadModel>(new AgentSetupReadModel
                    {
                        IsCreated = true,
                        TenantId = TenantId,
                        AgentId = AgentId,
                        DisplayName = "protected-setup-label",
                        ConfigurationVersion = 1,
                        ApproverPolicySources = boundary == "store-no-policy" ? [] : [configured],
                        ApproverPolicyDisclosure = ApproverPolicyBasisDisclosure.OperatorOnly,
                    }, "etag"));
            });
        _approvers.ResolveAsync(Arg.Any<string>(), Arg.Any<AgentApproverPolicy>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (boundary is "approver" or "approver-failure")
                {
                    cancellation.Cancel();
                }

                return boundary == "approver-failure"
                    ? Task.FromException<ApproverPolicyResolutionResult>(new InvalidOperationException("unavailable-approver-fixture"))
                    : Task.FromResult(new ApproverPolicyResolutionResult([new(configured.Kind, ApproverSourceOutcome.Resolved)
                    {
                        Source = configured,
                    }]));
            });
        if (boundary == "before")
        {
            cancellation.Cancel();
        }
    }

    private void AssertNoLaterReads(string boundary)
    {
        if (boundary is "before" or "authority" or "denied-authority")
        {
            _store.ReceivedCalls().ShouldBeEmpty();
        }

        if (boundary is not ("approver" or "approver-failure"))
        {
            _approvers.ReceivedCalls().ShouldBeEmpty();
        }
    }

    private EventStoreAgentAdministrationOperations Operations()
    {
        var dispatcher = Substitute.For<IAgentCommandDispatcher>();
        return new(_context, new AgentAdministrationOrchestrator(dispatcher), new AgentResponseModeOrchestrator(dispatcher),
            new AgentActivationProviderRevalidation(Substitute.For<IProviderCatalogReader>(), _approvers, dispatcher),
            _store, Options.Create(new AgentSetupReadModelOptions()), new AgentCommandIdentityFactory(),
            Substitute.For<IAgentCommandStatusReader>(), _approvers);
    }
}
