using System.Security.Claims;
using System.Text.Json;

using Hexalith.Agents.AgentInteraction;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Contracts.AgentInteraction.Queries;
using Hexalith.Agents.Server.Application.Queries;
using Hexalith.Agents.Server.Ports;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;
using Shouldly;

namespace Hexalith.Agents.Server.Tests;

public sealed class AuditQueryIsolationTests
{
    [Theory]
    [InlineData(false, "verified-gateway")]
    [InlineData(true, "verified-gateway")]
    [InlineData(false, "delegated-owner")]
    [InlineData(true, "delegated-owner")]
    [InlineData(false, "delegated-without-origin")]
    [InlineData(true, "delegated-without-origin")]
    [InlineData(false, "bound-owner")]
    [InlineData(true, "bound-owner")]
    [InlineData(false, "human")]
    [InlineData(true, "human")]
    [InlineData(false, "unbound-workload")]
    [InlineData(true, "unbound-workload")]
    [InlineData(false, "missing-context")]
    [InlineData(true, "missing-context")]
    [InlineData(false, "foreign-subject")]
    [InlineData(true, "foreign-subject")]
    [InlineData(false, "foreign-tenant")]
    [InlineData(true, "foreign-tenant")]
    public async Task DispatcherBindsOriginatingIdentityBeforeAuditAuthority(bool hostAuthority, string origin)
    {
        QueryEnvelope query = Envelope(GetAgentInteractionStatusQuery.QueryType);
        QueryCallerAuthority? callerAuthority = origin switch
        {
            "verified-gateway" => new("authenticated-caller", [], []),
            "delegated-owner" => new("delegated-owner-query", [], [])
            {
                OriginatingContext = new(query.UserId, null, false, null, ["read"], ["gateway"]),
            },
            "delegated-without-origin" => new("delegated-owner-query", [], []),
            "bound-owner" => new("bound-owner-query", [], []),
            _ => null,
        };
        string authenticatedSubject = callerAuthority is not null || origin == "foreign-subject" ? "another-user" : query.UserId;
        string authenticatedTenant = callerAuthority is not null || origin == "foreign-tenant" ? "another-tenant" : query.TenantId;
        List<Claim> claims = [new("sub", authenticatedSubject), new("tenantId", authenticatedTenant)];
        if (callerAuthority is not null || origin == "unbound-workload")
        {
            claims.Add(new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"));
            claims.Add(new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery));
        }
        if (callerAuthority is not null)
        {
            query = query with
            {
                OriginalActorId = query.UserId,
                CallerAuthority = callerAuthority,
                IsDelegated = origin != "verified-gateway",
            };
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
        ITenantAccessReader tenant = Substitute.For<ITenantAccessReader>();
        tenant.ReadAsync(query.TenantId, query.UserId, string.Empty, Arg.Any<CancellationToken>()).Returns(
            new TenantAccessReadResult(AgentInteractionGateOutcome.Satisfied, true)
            {
                CurrentActor = AgentInteractionAuditQueryHandlerTests.Actor(query.TenantId, query.UserId),
                Authority = new(clock, clock.Now, clock.Now.AddMinutes(1)),
            });
        IAgentInteractionAuditAuthority authority = Authorized();
        IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Available(query.TenantId, query.AggregateId, State()));
        var services = new ServiceCollection()
            .AddSingleton<IHttpContextAccessor>(accessor)
            .AddSingleton<IAgentAdministrationContextProvider, HttpAgentAdministrationContextProvider>()
            .AddSingleton(tenant)
            .AddSingleton(reader)
            .AddTransient<IDomainQueryHandler, GetAgentInteractionStatusQueryHandler>();
        if (hostAuthority)
        {
            services.AddSingleton(authority);
        }
        await using ServiceProvider provider = services.BuildServiceProvider();

        QueryResult result = await DomainQueryDispatcher.ExecuteAsync(provider, query, CancellationToken.None);

        bool allowed = origin is "verified-gateway" or "delegated-owner" or "human";
        result.GetPayload().GetProperty("status").GetString().ShouldBe(allowed ? "Success" : "NotAuthorized");
        VerifiedQueryCaller.Get(accessor.HttpContext).ShouldBeNull();
        if (!allowed)
        {
            result.GetPayload().GetRawText().ShouldNotContain("poison");
            tenant.ReceivedCalls().ShouldBeEmpty();
            authority.ReceivedCalls().ShouldBeEmpty();
            reader.ReceivedCalls().ShouldBeEmpty();
            return;
        }

        var target = new AgentAuditReadTarget(query.TenantId, query.UserId, query.AggregateId, query.QueryType);
        await tenant.Received(hostAuthority ? 0 : 1).ReadAsync(query.TenantId, query.UserId, string.Empty, Arg.Any<CancellationToken>());
        await authority.Received(hostAuthority ? 1 : 0).AuthorizeAsync(target, Arg.Any<CancellationToken>());
        await reader.Received(1).ReadAsync(query.TenantId, query.AggregateId, Arg.Any<CancellationToken>());
    }

    public static IEnumerable<object[]> ScopeMismatches()
    {
        for (int handler = 0; handler < 9; handler++)
        {
            foreach (string fault in new[] { "tenant", "aggregate", "both", "missing-tenant", "missing-aggregate", "legacy", "state", "empty-state", "null-result" })
            {
                yield return [handler, fault];
            }
        }
    }

    [Theory]
    [MemberData(nameof(ScopeMismatches))]
    public async Task MisroutedStateReturnsOnlyTheUnavailablePayload(int handlerIndex, string fault)
    {
        AgentInteractionState state = State();
        AgentInteractionAuditStateReadResult read = AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", state);
        read = fault switch
        {
            "tenant" => read with { SourceTenantId = "foreign-tenant" },
            "aggregate" => read with { SourceAggregateId = "foreign-interaction" },
            "both" => read with { SourceTenantId = "foreign-tenant", SourceAggregateId = "foreign-interaction" },
            "missing-tenant" => read with { SourceTenantId = null },
            "missing-aggregate" => read with { SourceAggregateId = null },
            "legacy" => AgentInteractionAuditStateReadResult.Available(state),
            "null-result" => null!,
            _ => read,
        };
        if (fault is "state" or "empty-state")
        {
            state.AgentInteractionId = fault == "state" ? "foreign-interaction" : string.Empty;
        }

        IAgentInteractionAuditStateReader reader = Reader(read);
        AgentInteractionAuditQueryHandlerBase handler = Handler(handlerIndex, reader, Authorized());
        AgentInteractionAuditQueryHandlerBase unavailable = Handler(handlerIndex, Reader(AgentInteractionAuditStateReadResult.Unavailable), Authorized());

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);
        QueryResult expected = await unavailable.ExecuteAsync(Envelope(unavailable.QueryType), CancellationToken.None);

        result.Success.ShouldBeTrue();
        string json = JsonSerializer.Serialize(result.GetPayload());
        json.ShouldBe(JsonSerializer.Serialize(expected.GetPayload()));
        json.ShouldNotContain("foreign");
        json.ShouldNotContain("poison");
        json.ShouldNotContain("interaction-1");
        await reader.Received(1).ReadAsync("tenant-1", "interaction-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeniedTenantNeverReadsAnyAuditState()
    {
        for (int index = 0; index < 9; index++)
        {
            IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Available("foreign-tenant", "foreign-interaction", State()));
            AgentInteractionAuditQueryHandlerBase handler = Handler(index, reader, Substitute.For<IAgentInteractionAuditAuthority>());

            QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

            JsonSerializer.Serialize(result.GetPayload()).ShouldNotContain("poison");
            await reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default!, default);
        }
    }

    [Fact]
    public async Task ScopedAbsenceStillUsesTheHandlerMissingStatePayload()
    {
        for (int index = 0; index < 9; index++)
        {
            AgentInteractionAuditQueryHandlerBase handler = Handler(index,
                Reader(AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", null)), Authorized());

            QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

            result.Success.ShouldBeTrue();
            string json = JsonSerializer.Serialize(result.GetPayload());
            json.ShouldNotContain("poison");
            if (index == 8)
            {
                json.ShouldContain("Unknown");
            }
            else
            {
                json.ShouldContain("NotFound");
            }
        }
    }

    [Fact]
    public async Task CancellationDuringAuthorizationStopsBeforeStateAccess()
    {
        for (int index = 0; index < 9; index++)
        {
            using var cancellation = new CancellationTokenSource();
            IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", State()));
            IAgentInteractionAuditAuthority authority = Substitute.For<IAgentInteractionAuditAuthority>();
            authority.AuthorizeAsync(Arg.Any<AgentAuditReadTarget>(), Arg.Any<CancellationToken>()).Returns(_ =>
            {
                cancellation.Cancel();
                return (AgentInteractionAuditGrant?)null;
            });
            AgentInteractionAuditQueryHandlerBase handler = Handler(index, reader, authority);

            await Should.ThrowAsync<OperationCanceledException>(() => handler.ExecuteAsync(Envelope(handler.QueryType), cancellation.Token));

            await reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default!, default);
        }
    }

    [Fact]
    public async Task CancellationDuringStateReadStopsBeforeRendering()
    {
        for (int index = 0; index < 9; index++)
        {
            using var cancellation = new CancellationTokenSource();
            IAgentInteractionAuditStateReader reader = Substitute.For<IAgentInteractionAuditStateReader>();
            reader.ReadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    cancellation.Cancel();
                    return AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", State());
                });
            AgentInteractionAuditQueryHandlerBase handler = Handler(index, reader, Authorized());

            await Should.ThrowAsync<OperationCanceledException>(() => handler.ExecuteAsync(Envelope(handler.QueryType), cancellation.Token));
        }
    }

    /// <summary>Foreign host or tenant authority cancellation does not reach the protected audit reader.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForeignAuditAuthorityCancellationDeniesBeforeStateRead(bool hostAuthority)
    {
        var exception = new OperationCanceledException("private-audit-authority");
        var reader = Substitute.For<IAgentInteractionAuditStateReader>();
        IAgentInteractionAuditAuthority? authority = hostAuthority ? Substitute.For<IAgentInteractionAuditAuthority>() : null;
        if (authority is not null)
        {
            authority.AuthorizeAsync(Arg.Any<AgentAuditReadTarget>(), CancellationToken.None)
                .Returns(Task.FromException<AgentInteractionAuditGrant?>(exception));
        }
        var tenant = Substitute.For<ITenantAccessReader>();
        tenant.ReadAsync("tenant-1", "user-1", string.Empty, CancellationToken.None)
            .Returns(Task.FromException<TenantAccessReadResult>(exception));
        AgentInteractionAuditQueryHandlerBase handler = Handler(0, reader, authority, tenant);

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

        result.GetPayload().GetProperty("status").GetString().ShouldBe("NotAuthorized");
        result.GetPayload().GetRawText().ShouldNotContain(exception.Message);
        reader.ReceivedCalls().ShouldBeEmpty();
        await tenant.Received(hostAuthority ? 0 : 1).ReadAsync("tenant-1", "user-1", string.Empty, CancellationToken.None);
    }

    /// <summary>The audit reader's foreign cancellation matches the safe typed failure, with expiry and request cancellation first.</summary>
    [Theory]
    [InlineData(0, "current")]
    [InlineData(3, "current")]
    [InlineData(8, "current")]
    [InlineData(0, "expired")]
    [InlineData(3, "expired")]
    [InlineData(8, "expired")]
    [InlineData(3, "caller-cancelled")]
    public async Task ForeignAuditStateCancellationCannotDiscloseState(int index, string scenario)
    {
        using var request = new CancellationTokenSource();
        var clock = new Story54TimeProvider();
        DateTimeOffset deadline = clock.Now.AddMinutes(1);
        var tenant = Substitute.For<ITenantAccessReader>();
        tenant.ReadAsync("tenant-1", "user-1", string.Empty, request.Token).Returns(clock.CreateTenantGrant("tenant-1", "user-1"));
        var reader = Substitute.For<IAgentInteractionAuditStateReader>();
        var exception = new OperationCanceledException("private-audit-state");
        reader.ReadAsync("tenant-1", "interaction-1", request.Token).Returns<Task<AgentInteractionAuditStateReadResult>>(_ =>
        {
            if (scenario is "expired" or "caller-cancelled")
            {
                clock.Now = deadline;
            }
            if (scenario == "caller-cancelled")
            {
                request.Cancel();
                return Task.FromException<AgentInteractionAuditStateReadResult>(new InvalidOperationException("late-audit-fault"));
            }

            return Task.FromException<AgentInteractionAuditStateReadResult>(exception);
        });
        AgentInteractionAuditQueryHandlerBase handler = Handler(index, reader, authority: null, tenant);
        QueryEnvelope query = Envelope(handler.QueryType);

        Task<QueryResult> execution = handler.ExecuteAsync(query, request.Token);
        if (scenario == "caller-cancelled")
        {
            (await Should.ThrowAsync<OperationCanceledException>(() => execution)).CancellationToken.ShouldBe(request.Token);
        }
        else
        {
            AgentInteractionAuditQueryHandlerBase comparison = Handler(index, Reader(AgentInteractionAuditStateReadResult.Unavailable),
                scenario == "expired" ? null : Authorized());
            QueryResult expected = await comparison.ExecuteAsync(query, request.Token);
            string payload = (await execution).GetPayload().GetRawText();
            payload.ShouldBe(expected.GetPayload().GetRawText());
            payload.ShouldNotContain(exception.Message);
            payload.ShouldNotContain("interaction-1");
        }

        await reader.Received(1).ReadAsync("tenant-1", "interaction-1", request.Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TenantAuthorityMustRemainCurrentUntilTheReadCompletes(bool expireDuringRead)
    {
        var clock = new Story54TimeProvider();
        AgentAuthorityValidity? lifetime = expireDuringRead ? new(clock, clock.Now, clock.Now.AddSeconds(1)) : null;
        ITenantAccessReader tenant = Substitute.For<ITenantAccessReader>();
        tenant.ReadAsync("tenant-1", "user-1", string.Empty, Arg.Any<CancellationToken>())
            .Returns(new TenantAccessReadResult(AgentInteractionGateOutcome.Satisfied, true)
            {
                Authority = lifetime,
                CurrentActor = AgentInteractionAuditQueryHandlerTests.Actor("tenant-1", "user-1"),
            });
        IAgentInteractionAuditStateReader reader = Substitute.For<IAgentInteractionAuditStateReader>();
        reader.ReadAsync("tenant-1", "interaction-1", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            clock.Now = clock.Now.AddSeconds(1);
            return AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", State());
        });
        var handler = new GetAgentInteractionStatusQueryHandler(reader, tenant, contextProvider: AgentInteractionAuditQueryHandlerTests.QueryIdentity());

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

        result.GetPayload().GetProperty("status").GetString().ShouldBe("NotAuthorized");
        await reader.Received(expireDuringRead ? 1 : 0).ReadAsync("tenant-1", "interaction-1", Arg.Any<CancellationToken>());
    }

    public static IEnumerable<object[]> TenantGrantMismatches()
    {
        foreach (int handler in new[] { 0, 1, 3, 8 })
        {
            foreach (string fault in new[] { "null-grant", "missing-actor", "wrong-tenant", "wrong-subject",
                "blank-actor", "blank-party", "binding-version", "source-position", "default-observed", "future-observed",
                "non-utc-observed", "non-utc-deadline", "expired-actor", "dependency" })
            {
                yield return [handler, fault];
            }
        }
    }

    [Theory]
    [MemberData(nameof(TenantGrantMismatches))]
    public async Task TenantFallbackRefusesIncompleteCurrentHumanEvidenceBeforeAuditStateAccess(int index, string fault)
    {
        var clock = new Story54TimeProvider();
        TenantAccessReadResult access = clock.CreateTenantGrant("tenant-1", "user-1");
        CurrentHumanActorEvidence actor = access.CurrentActor!;
        access = access with
        {
            CurrentActor = fault switch
            {
                "missing-actor" => null,
                "wrong-tenant" => actor with { TenantId = "foreign-tenant" },
                "wrong-subject" => actor with { Subject = "foreign-subject" },
                "blank-actor" => actor with { ActorId = " " },
                "blank-party" => actor with { PartyId = string.Empty },
                "binding-version" => actor with { BindingVersion = 0 },
                "source-position" => actor with { SourcePosition = 0 },
                "default-observed" => actor with { ObservedAt = default },
                "future-observed" => actor with { ObservedAt = clock.Now.AddSeconds(1) },
                "non-utc-observed" => actor with { ObservedAt = clock.Now.ToOffset(TimeSpan.FromHours(1)) },
                "non-utc-deadline" => actor with { ValidUntil = actor.ValidUntil.ToOffset(TimeSpan.FromHours(1)) },
                "expired-actor" => actor with { ObservedAt = clock.Now.AddSeconds(-1), ValidUntil = clock.Now },
                _ => actor,
            },
            Dependency = fault == "dependency" ? new("EXT-PARTIES-1") : null,
        };
        ITenantAccessReader tenant = Substitute.For<ITenantAccessReader>();
        tenant.ReadAsync("tenant-1", "user-1", string.Empty, Arg.Any<CancellationToken>())
            .Returns(fault == "null-grant" ? null! : access);
        IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", State()));
        AgentInteractionAuditQueryHandlerBase handler = Handler(index, reader, authority: null, tenant);
        AgentInteractionAuditQueryHandlerBase denied = Handler(index, reader, authority: null);

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);
        QueryResult expected = await denied.ExecuteAsync(Envelope(denied.QueryType), CancellationToken.None);

        result.GetPayload().GetRawText().ShouldBe(expected.GetPayload().GetRawText());
        result.GetPayload().GetRawText().ShouldNotContain("poison");
        result.GetPayload().GetRawText().ShouldNotContain("EXT-PARTIES-1");
        reader.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(8, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(8, false)]
    public async Task TenantFallbackRetainsTheEarlierActorDeadlineAcrossAuditStateRead(int index, bool expires)
    {
        var clock = new Story54TimeProvider();
        TenantAccessReadResult access = clock.CreateTenantGrant("tenant-1", "user-1");
        DateTimeOffset expiresAt = clock.Now.AddSeconds(5);
        ITenantAccessReader tenant = Substitute.For<ITenantAccessReader>();
        tenant.ReadAsync("tenant-1", "user-1", string.Empty, Arg.Any<CancellationToken>())
            .Returns(access with { CurrentActor = access.CurrentActor! with { ValidUntil = expiresAt } });
        IAgentInteractionAuditStateReader reader = Substitute.For<IAgentInteractionAuditStateReader>();
        AgentInteractionAuditStateReadResult read = AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", State());
        reader.ReadAsync("tenant-1", "interaction-1", Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await Task.Yield();
                clock.Now = expires ? expiresAt : expiresAt.AddTicks(-1);
                return read;
            });
        AgentInteractionAuditQueryHandlerBase handler = Handler(index, reader, authority: null, tenant);
        AgentInteractionAuditQueryHandlerBase comparison = expires
            ? Handler(index, reader, authority: null)
            : Handler(index, Reader(read), Authorized());

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);
        QueryResult expected = await comparison.ExecuteAsync(Envelope(comparison.QueryType), CancellationToken.None);

        result.GetPayload().GetRawText().ShouldBe(expected.GetPayload().GetRawText());
        await reader.Received(1).ReadAsync("tenant-1", "interaction-1", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(AgentAuditAudience.TenantOperations, "approver", "poison-conversation", "proposal", null, false)]
    [InlineData(AgentAuditAudience.EligibleApprover, "approver", "poison-conversation", "proposal", null, true)]
    [InlineData(AgentAuditAudience.EligibleApprover, "approver", "other", "proposal", null, false)]
    [InlineData(AgentAuditAudience.EligibleApprover, "approver", "poison-conversation", "other", null, false)]
    [InlineData(AgentAuditAudience.EligibleApprover, "poison-party", "poison-conversation", "proposal", null, false)]
    [InlineData(AgentAuditAudience.ComplianceInspector, null, "poison-conversation", null, "case", true)]
    [InlineData(AgentAuditAudience.ComplianceInspector, null, "poison-conversation", null, null, false)]
    public async Task ContextRequiresTheMatchingProposalOrGovernedCase(AgentAuditAudience audience, string? party,
        string conversation, string? proposal, string? inspectionCase, bool allowed)
    {
        AgentInteractionState state = State();
        state.ProposalEvidence = new("proposal", "poison-conversation", "version", 1, 1, null);
        state.GenerationAttemptContext = new(AgentInteractionContextLoadOutcome.Unavailable, AgentInteractionContextMode.Blocked)
        {
            BlockReason = AgentInteractionContextBlockReason.ContextReadUnavailable,
        };
        IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", state));
        var clock = new Story54TimeProvider();
        IAgentInteractionAuditAuthority authority = Substitute.For<IAgentInteractionAuditAuthority>();
        authority.AuthorizeAsync(Arg.Any<AgentAuditReadTarget>(), Arg.Any<CancellationToken>()).Returns(call =>
            new AgentInteractionAuditGrant(call.Arg<AgentAuditReadTarget>(), audience, new(clock, clock.Now, clock.Now.AddMinutes(1)),
                party, conversation, proposal, inspectionCase));
        var handler = new GetAgentInteractionContextEvidenceQueryHandler(reader, new DeferredTenantAccessReader(), authority, contextProvider: AgentInteractionAuditQueryHandlerTests.QueryIdentity());

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

        JsonElement payload = result.GetPayload();
        payload.GetProperty("status").GetString().ShouldBe(allowed ? "Success" : "NotAuthorized");
        if (allowed)
        {
            payload.GetProperty("evidence").GetProperty("generationAttemptContext").GetProperty("loadOutcome").GetString().ShouldBe("Unavailable");
        }
        else
        {
            payload.GetProperty("evidence").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AttemptContextRequiresFreshScopedAuditState(bool isFresh)
    {
        AgentInteractionState state = State();
        var context = new AgentAttemptContextEvidence(AgentInteractionContextLoadOutcome.Loaded, AgentInteractionContextMode.Full)
        {
            Budget = new(123, 1, 1_000, 100, 10, 100, 800),
        };
        state.GenerationAttemptContext = context;
        state.ProposalRegenerationEvidence = state.ProposalRegenerationEvidence.ShouldNotBeNull() with { AttemptContext = context };
        IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", state, isFresh));
        IAgentInteractionAuditAuthority authority = Authorized();
        var contextHandler = new GetAgentInteractionContextEvidenceQueryHandler(reader, new DeferredTenantAccessReader(), authority, contextProvider: AgentInteractionAuditQueryHandlerTests.QueryIdentity());
        var regenerationHandler = new GetAgentProposalRegenerationEvidenceQueryHandler(reader, new DeferredTenantAccessReader(), authority, contextProvider: AgentInteractionAuditQueryHandlerTests.QueryIdentity());
        var operationsHandler = new GetAgentGenerationEvidenceQueryHandler(reader, new DeferredTenantAccessReader(), authority, contextProvider: AgentInteractionAuditQueryHandlerTests.QueryIdentity());

        QueryResult scopedContext = await contextHandler.ExecuteAsync(Envelope(contextHandler.QueryType), CancellationToken.None);
        QueryResult scopedRegeneration = await regenerationHandler.ExecuteAsync(Envelope(regenerationHandler.QueryType), CancellationToken.None);
        QueryResult operations = await operationsHandler.ExecuteAsync(Envelope(operationsHandler.QueryType), CancellationToken.None);

        scopedContext.GetPayload().GetProperty("evidence").TryGetProperty("generationAttemptContext", out _).ShouldBe(isFresh);
        scopedRegeneration.GetPayload().GetProperty("evidence").TryGetProperty("attemptContext", out _).ShouldBe(isFresh);
        string operationsJson = operations.GetPayload().GetRawText();
        operationsJson.ShouldContain("poison-attempt");
        operationsJson.ShouldNotContain("attemptContext", Case.Insensitive);
        operationsJson.ShouldNotContain("fullContextTokenCount");
    }

    [Theory]
    [InlineData("poison-party", true)]
    [InlineData("other-party", false)]
    public async Task CallerStatusDisclosesOnlyTheOutcomeOfTheirOwnCall(string party, bool allowed)
    {
        var clock = new Story54TimeProvider();
        IAgentInteractionAuditAuthority authority = Substitute.For<IAgentInteractionAuditAuthority>();
        authority.AuthorizeAsync(Arg.Any<AgentAuditReadTarget>(), Arg.Any<CancellationToken>()).Returns(call =>
            new AgentInteractionAuditGrant(call.Arg<AgentAuditReadTarget>(), AgentAuditAudience.Caller,
                new(clock, clock.Now, clock.Now.AddMinutes(1)), PartyId: party));
        var handler = new GetAgentInteractionStatusQueryHandler(
            Reader(AgentInteractionAuditStateReadResult.Available("tenant-1", "interaction-1", State())), new DeferredTenantAccessReader(), authority,
            AgentInteractionAuditQueryHandlerTests.QueryIdentity());

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

        var payload = result.Payload<AgentInteractionInspectionResult>();
        payload.Status.ShouldBe(allowed ? AgentInteractionInspectionStatus.Success : AgentInteractionInspectionStatus.NotAuthorized);
        if (allowed)
        {
            payload.View.ShouldNotBeNull().Status.ShouldBe(AgentInteractionStatus.Requested);
        }
        JsonSerializer.Serialize(result.GetPayload()).ShouldNotContain("poison");
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("resource")]
    [InlineData("subject")]
    [InlineData("operation")]
    public async Task MisroutedAuthorityRefusesBeforeStateAccess(string fault)
    {
        var clock = new Story54TimeProvider();
        var expected = new AgentAuditReadTarget("tenant-1", "user-1", "interaction-1", GetAgentInteractionStatusQuery.QueryType);
        AgentAuditReadTarget returned = fault switch
        {
            "tenant" => expected with { TenantId = "other" },
            "resource" => expected with { InteractionId = "other" },
            "subject" => expected with { Subject = "other" },
            _ => expected with { QueryType = GetAgentInteractionContextEvidenceQuery.QueryType },
        };
        IAgentInteractionAuditAuthority authority = Substitute.For<IAgentInteractionAuditAuthority>();
        authority.AuthorizeAsync(expected, Arg.Any<CancellationToken>()).Returns(new AgentInteractionAuditGrant(
            returned, AgentAuditAudience.TenantOperations, new(clock, clock.Now, clock.Now.AddMinutes(1))));
        IAgentInteractionAuditStateReader reader = Reader(AgentInteractionAuditStateReadResult.Unavailable);
        var handler = new GetAgentInteractionStatusQueryHandler(reader, new DeferredTenantAccessReader(), authority, contextProvider: AgentInteractionAuditQueryHandlerTests.QueryIdentity());

        QueryResult result = await handler.ExecuteAsync(Envelope(handler.QueryType), CancellationToken.None);

        result.GetPayload().GetProperty("status").GetString().ShouldBe("NotAuthorized");
        await reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default!, default);
    }

    private static IAgentInteractionAuditStateReader Reader(AgentInteractionAuditStateReadResult read)
    {
        IAgentInteractionAuditStateReader reader = Substitute.For<IAgentInteractionAuditStateReader>();
        reader.ReadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(read);
        return reader;
    }

    private static IAgentInteractionAuditAuthority Authorized()
    {
        var clock = new Story54TimeProvider();
        IAgentInteractionAuditAuthority authority = Substitute.For<IAgentInteractionAuditAuthority>();
        authority.AuthorizeAsync(Arg.Any<AgentAuditReadTarget>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            AgentAuditReadTarget target = call.Arg<AgentAuditReadTarget>();
            AgentAuditAudience audience = target.QueryType switch
            {
                GetAgentPostingEvidenceQuery.QueryType => AgentAuditAudience.Participant,
                GetAgentInteractionContextEvidenceQuery.QueryType or GetAgentProposalApprovalEvidenceQuery.QueryType
                    or GetAgentProposalEditEvidenceQuery.QueryType or GetAgentProposalRegenerationEvidenceQuery.QueryType
                    => AgentAuditAudience.ComplianceInspector,
                _ => AgentAuditAudience.TenantOperations,
            };
            return new AgentInteractionAuditGrant(target, audience, new(clock, clock.Now, clock.Now.AddMinutes(1)),
                ConversationId: "poison-conversation", InspectionCaseId: "case-1");
        });
        return authority;
    }

    private static AgentInteractionAuditQueryHandlerBase Handler(int index, IAgentInteractionAuditStateReader reader,
        IAgentInteractionAuditAuthority? authority, ITenantAccessReader? tenant = null)
    {
        tenant ??= new DeferredTenantAccessReader();
        IAgentAdministrationContextProvider identity = AgentInteractionAuditQueryHandlerTests.QueryIdentity();
        return index switch
        {
            0 => new GetAgentInteractionStatusQueryHandler(reader, tenant, authority, identity),
            1 => new GetAgentInteractionGateEvidenceQueryHandler(reader, tenant, authority, identity),
            2 => new GetAgentInteractionContextEvidenceQueryHandler(reader, tenant, authority, identity),
            3 => new GetAgentGenerationEvidenceQueryHandler(reader, tenant, authority, identity),
            4 => new GetAgentPostingEvidenceQueryHandler(reader, tenant, authority, identity),
            5 => new GetAgentProposalEditEvidenceQueryHandler(reader, tenant, authority, identity),
            6 => new GetAgentProposalRegenerationEvidenceQueryHandler(reader, tenant, authority, identity),
            7 => new GetAgentProposalApprovalEvidenceQueryHandler(reader, tenant, authority, identity),
            _ => new GetAgentAuditAvailabilityQueryHandler(reader, tenant, authority, identity),
        };
    }

    private static QueryEnvelope Envelope(string queryType)
        => new("tenant-1", "agent-interaction", "interaction-1", queryType, [], "corr-1", "user-1", isGlobalAdmin: true);

    private static AgentInteractionState State()
        => new()
        {
            IsRequested = true,
            AgentInteractionId = "interaction-1",
            AgentId = "poison-agent",
            CallerPartyId = "poison-party",
            SourceConversationId = "poison-conversation",
            Prompt = "poison-prompt",
            Status = AgentInteractionStatus.Requested,
            GeneratedVersions = [new("poison-version", "poison-attempt", AgentGenerationKind.Generated, "poison-content", "poison-provider", "poison-model", 1, 1, 1, 1)],
            PostingEvidence = new("poison-message", "poison-conversation", "poison-party", "poison-version"),
            ProposalEditEvidence = new("poison-proposal", "poison-conversation", "poison-edited-version", "poison-source-version",
                "poison-editor", 1, ApproverPolicyValidationStatus.Valid, ApproverPolicyBasisDisclosure.UserVisible),
            ProposalRegenerationEvidence = new("poison-proposal", "poison-conversation", "poison-regenerated-version", "poison-attempt",
                "poison-requester", "poison-provider", "poison-model", 1, 1, 1, ApproverPolicyValidationStatus.Valid, ApproverPolicyBasisDisclosure.UserVisible),
            ProposalApprovalEvidence = new("poison-proposal", "poison-conversation", "poison-approved-version", "poison-approver",
                1, ApproverPolicyValidationStatus.Valid, ApproverPolicyBasisDisclosure.UserVisible, "poison-party", "poison-message", "poison-key", "poison-posted-message"),
        };
}
