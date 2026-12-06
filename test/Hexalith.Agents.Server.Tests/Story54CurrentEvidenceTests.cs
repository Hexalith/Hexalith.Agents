using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Contracts.Security;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>Local current-evidence invariants; source substitutes establish no external availability.</summary>
public sealed class Story54CurrentEvidenceTests
{
    /// <summary>Verifies that tenant authority requires contiguous events equal to current head.</summary>
    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(3, 2, false)]
    [InlineData(2, 3, false)]
    public void TenantAuthorityRequiresContiguousEventsEqualToCurrentHead(long head, long grantPosition, bool allowed)
    {
        var clock = new Story54TimeProvider();
        var evidence = new TenantAuthorityEvidence("tenant-a", "tenants", head, clock.Now, clock.Now.AddSeconds(5),
            [new(1, string.Empty, null, "TenantActive", true), new(grantPosition, "actor-a", null, "Agents.Administrator", true)],
            SourceAggregateId: "tenant-a");
        ProjectedTenantAccessReader.Grants(evidence, "tenant-a", "actor-a", "Agents.Administrator", null, false, clock.Now).ShouldBe(allowed);
    }

    /// <summary>Verifies that revocation and global source substitution fail closed.</summary>
    [Fact]
    public void RevocationAndGlobalSourceSubstitutionFailClosed()
    {
        var clock = new Story54TimeProvider();
        var evidence = new TenantAuthorityEvidence("system", "global-administrators", 2, clock.Now, clock.Now.AddSeconds(5),
            [new(1, "actor-a", null, "Agents.PlatformOperator", true), new(2, "actor-a", null, "Agents.PlatformOperator", false)],
            SourceAggregateId: "global-administrators");
        ProjectedTenantAccessReader.Grants(evidence, "system", "actor-a", "Agents.PlatformOperator", null, true, clock.Now).ShouldBeFalse();
        ProjectedTenantAccessReader.Grants(evidence with { Domain = "tenants" }, "system", "actor-a", "Agents.PlatformOperator", null, true, clock.Now).ShouldBeFalse();
    }

    /// <summary>Verifies that the actor's latest role assignment decides whichever Party it names.</summary>
    [Theory]
    [InlineData("party-a", true, "party-a", true)]
    [InlineData(null, false, "party-a", false)]
    [InlineData("party-b", false, "party-a", false)]
    [InlineData("party-b", true, "party-a", false)]
    [InlineData("party-b", true, "party-b", true)]
    public void LatestActorRoleAssignmentDecidesWhicheverPartyItNames(string? laterParty, bool laterGranted, string requestedParty, bool allowed)
    {
        var clock = new Story54TimeProvider();
        var evidence = new TenantAuthorityEvidence("tenant-a", "tenants", 3, clock.Now, clock.Now.AddSeconds(5),
            [new(1, string.Empty, null, "TenantActive", true), new(2, "actor-a", "party-a", "User", true),
                new(3, "actor-a", laterParty, "User", laterGranted)],
            SourceAggregateId: "tenant-a");
        ProjectedTenantAccessReader.Grants(evidence, "tenant-a", "actor-a", "User", requestedParty, false, clock.Now).ShouldBe(allowed);
    }

    /// <summary>Verifies that a Party-bound administrator revocation still revokes the Party-free administrator.</summary>
    [Fact]
    public void PartyBoundAdministratorRevocationRevokesThePartyFreeAssignment()
    {
        var clock = new Story54TimeProvider();
        var evidence = new TenantAuthorityEvidence("tenant-a", "tenants", 3, clock.Now, clock.Now.AddSeconds(5),
            [new(1, string.Empty, null, "TenantActive", true), new(2, "actor-a", null, "Agents.Administrator", true),
                new(3, "actor-a", "party-a", "Agents.Administrator", false)],
            SourceAggregateId: "tenant-a");
        ProjectedTenantAccessReader.Grants(evidence, "tenant-a", "actor-a", "Agents.Administrator", null, false, clock.Now).ShouldBeFalse();
    }

    /// <summary>Verifies that other FR-33 role history keeps the fold current while unknown roles block it.</summary>
    [Theory]
    [InlineData("Agents.Approver", true)]
    [InlineData("Agents.AuditOperator", true)]
    [InlineData("Agents.Operator", true)]
    [InlineData("Agents.Unknown", false)]
    [InlineData("agents.approver", false)]
    [InlineData("", false)]
    public void OtherFr33RoleHistoryKeepsTheFoldCurrentWhileUnknownRolesBlock(string otherRole, bool allowed)
    {
        var clock = new Story54TimeProvider();
        var evidence = new TenantAuthorityEvidence("tenant-a", "tenants", 3, clock.Now, clock.Now.AddSeconds(5),
            [new(1, string.Empty, null, "TenantActive", true), new(2, "actor-a", null, "Agents.Administrator", true),
                new(3, "actor-b", "party-b", otherRole, true)],
            SourceAggregateId: "tenant-a");
        ProjectedTenantAccessReader.Grants(evidence, "tenant-a", "actor-a", "Agents.Administrator", null, false, clock.Now).ShouldBe(allowed);
    }

    /// <summary>Verifies that committed dependency stops before any current source lookup.</summary>
    [Fact]
    public async Task CommittedDependencyStopsBeforeAnyCurrentSourceLookup()
    {
        var source = Substitute.For<ICurrentTenantAuthoritySource>();
        var reader = new ProjectedTenantAccessReader(source, new CommittedAgentDependencyAvailability(), new Story54TimeProvider());
        (await reader.ReadAsync("tenant-a", "actor-a", "party-a", CancellationToken.None)).Dependency.ShouldBe(new DependencyNotAvailable("EXT-HOST-1"));
        source.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>A failed Human or role lookup grants nothing and expiry or caller cancellation takes precedence.</summary>
    [Theory]
    [InlineData("actor")]
    [InlineData("roles")]
    [InlineData("expired")]
    [InlineData("caller-cancelled")]
    public async Task ForeignAuthorityCancellationReleasesNoTenantGrant(string boundary)
    {
        using var request = new CancellationTokenSource();
        using var dependency = new CancellationTokenSource();
        dependency.Cancel();
        var clock = new Story54TimeProvider();
        CurrentHumanActorEvidence actor = Story54PartyIdentityFixture.Actor(clock);
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync(actor.TenantId, actor.Subject, request.Token).Returns(boundary == "actor"
            ? Task.FromCanceled<CurrentHumanActorEvidence?>(dependency.Token)
            : Task.FromResult<CurrentHumanActorEvidence?>(actor));
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        tenants.ReadAsync(actor.TenantId, false, request.Token).Returns<Task<TenantAuthorityEvidence?>>(_ =>
        {
            if (boundary is "expired" or "caller-cancelled")
            {
                clock.Now = actor.ValidUntil;
            }
            if (boundary == "caller-cancelled")
            {
                request.Cancel();
                return Task.FromException<TenantAuthorityEvidence?>(new InvalidOperationException("late-failed-role-read"));
            }

            return Task.FromCanceled<TenantAuthorityEvidence?>(dependency.Token);
        });
        var reader = new ProjectedTenantAccessReader(tenants, Substitute.For<IAgentDependencyAvailability>(), clock, actors);

        Task<TenantAccessReadResult> execution = reader.ReadAsync(actor.TenantId, actor.Subject, actor.PartyId, request.Token);
        if (boundary == "caller-cancelled")
        {
            (await Should.ThrowAsync<OperationCanceledException>(() => execution)).CancellationToken.ShouldBe(request.Token);
        }
        else
        {
            TenantAccessReadResult result = await execution;
            result.Outcome.ShouldBe(boundary == "expired" ? AgentInteractionGateOutcome.Unauthorized : AgentInteractionGateOutcome.Unavailable);
            result.IsFresh.ShouldBeFalse();
            result.Authority.ShouldBeNull();
            result.CurrentActor.ShouldBeNull();
            request.IsCancellationRequested.ShouldBeFalse();
        }

        await actors.Received(1).ReadAsync(actor.TenantId, actor.Subject, request.Token);
        await tenants.Received(boundary == "actor" ? 0 : 1).ReadAsync(actor.TenantId, false, request.Token);
    }

    /// <summary>Foreign approver cancellation cannot accept a candidate or bypass rechecking earlier evidence.</summary>
    [Theory]
    [InlineData("source")]
    [InlineData("expired-after-source")]
    [InlineData("confirmation")]
    [InlineData("caller-cancelled")]
    public async Task ForeignApproverCancellationUsesUnavailableEvidence(string boundary)
    {
        using var request = new CancellationTokenSource();
        var clock = new Story54TimeProvider();
        var first = new ApproverPolicySource(ApproverPolicySourceKind.PredefinedParty, "party-a", null);
        var failed = new ApproverPolicySource(ApproverPolicySourceKind.PredefinedParty, "party-b", null);
        var later = new ApproverPolicySource(ApproverPolicySourceKind.PredefinedParty, "party-c", null);
        var source = Substitute.For<ICurrentApproverEvidenceSource>();
        const string tenant = "tenant-a";
        const string conversation = "conversation-a";
        bool confirm = boundary == "confirmation";
        bool expire = boundary == "expired-after-source";
        CurrentApproverEvidence candidate = Candidate(first, "actor-a", "party-a", true, clock);
        source.ReadAsync(tenant, first, conversation, request.Token).Returns(new[] { candidate });
        source.ReadAsync(tenant, failed, conversation, request.Token).Returns<Task<IReadOnlyList<CurrentApproverEvidence>>>(_ =>
        {
            if (expire)
            {
                clock.Now = candidate.Actor.ValidUntil;
            }
            if (boundary == "caller-cancelled")
            {
                request.Cancel();
                return Task.FromException<IReadOnlyList<CurrentApproverEvidence>>(new InvalidOperationException("late-approver-fault"));
            }

            return Task.FromException<IReadOnlyList<CurrentApproverEvidence>>(new OperationCanceledException("foreign-source-cancellation"));
        });
        source.ConfirmAsync(tenant, Arg.Any<IReadOnlyList<CurrentApproverEvidence>>(), request.Token)
            .Returns(Task.FromException<bool>(new OperationCanceledException("foreign-confirmation-cancellation")));
        ApproverPolicySource[] configured = boundary switch
        {
            "confirmation" => [first],
            "expired-after-source" or "caller-cancelled" => [first, failed, later],
            _ => [failed],
        };
        var resolver = new ProjectedApproverPolicyResolver(source, Substitute.For<IAgentDependencyAvailability>(), clock);
        var policy = new AgentApproverPolicy(configured, ApproverPolicyBasisDisclosure.OperatorOnly);

        Task<ApproverPolicyResolutionResult> execution = resolver.ResolveForActorAsync(
            tenant, policy, new("actor-a", "party-a", conversation), request.Token);
        if (boundary == "caller-cancelled")
        {
            (await Should.ThrowAsync<OperationCanceledException>(() => execution)).CancellationToken.ShouldBe(request.Token);
        }
        else
        {
            ApproverPolicyResolutionResult result = await execution;
            result.Authority.ShouldBeNull();
            result.Sources.Select(item => item.Source).ShouldBe(configured);
            foreach (ApproverSourceResolution item in result.Sources)
            {
                item.Outcome.ShouldBe(ApproverSourceOutcome.Unavailable);
                item.Evidence.ShouldBeNull();
                item.Candidates.ShouldBeEmpty();
            }
        }

        await source.Received(confirm ? 0 : 1).ReadAsync(tenant, failed, conversation, request.Token);
        await source.DidNotReceive().ReadAsync(tenant, later, conversation, request.Token);
        await source.Received(confirm ? 1 : 0).ConfirmAsync(tenant, Arg.Any<IReadOnlyList<CurrentApproverEvidence>>(), request.Token);
    }

    /// <summary>Verifies that multiple role members allow only the exact current human with source access.</summary>
    [Theory]
    [InlineData("actor-a", "party-a", true, true)]
    [InlineData("actor-b", "party-a", true, false)]
    [InlineData("actor-a", "party-b", true, false)]
    [InlineData("actor-a", "party-a", false, false)]
    public async Task MultipleRoleMembersAllowOnlyTheExactCurrentHumanWithSourceAccess(string actor, string party, bool readAccess, bool allowed)
    {
        var clock = new Story54TimeProvider();
        var role = new ApproverPolicySource(ApproverPolicySourceKind.TenantRole, null, "Approver");
        var source = Substitute.For<ICurrentApproverEvidenceSource>();
        source.ReadAsync("tenant-a", role, Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(new CurrentApproverEvidence[]
        {
            Candidate(role, "actor-a", "party-a", readAccess, clock), Candidate(role, "actor-b", "party-b", true, clock),
        });
        source.ConfirmAsync("tenant-a", Arg.Any<IReadOnlyList<CurrentApproverEvidence>>(), Arg.Any<CancellationToken>()).Returns(true);
        var resolver = new ProjectedApproverPolicyResolver(source, Substitute.For<IAgentDependencyAvailability>(), clock);
        var policy = new AgentApproverPolicy([role], ApproverPolicyBasisDisclosure.OperatorOnly);
        var result = await resolver.ResolveForActorAsync("tenant-a", policy, new(actor, party, "conversation-a"), CancellationToken.None);
        result.Sources.Single().Outcome.ShouldBe(allowed ? ApproverSourceOutcome.Resolved : ApproverSourceOutcome.Unauthorized);
        (await resolver.ResolveAsync("tenant-a", policy, CancellationToken.None)).Sources.Single().Outcome.ShouldBe(ApproverSourceOutcome.Resolved);
    }

    /// <summary>Verifies that an action is authorized by the union of approver sources and still fails closed on uncertainty.</summary>
    [Theory]
    [InlineData("actor-a", "party-a", false, ApproverPolicyValidationStatus.Valid)]
    [InlineData("actor-b", "party-b", false, ApproverPolicyValidationStatus.Valid)]
    [InlineData("actor-c", "party-c", false, ApproverPolicyValidationStatus.Unauthorized)]
    [InlineData("actor-a", "party-b", false, ApproverPolicyValidationStatus.Unauthorized)]
    [InlineData("actor-a", "party-a", true, ApproverPolicyValidationStatus.Unavailable)]
    public async Task ActionIsAuthorizedByTheUnionOfApproverSourcesAndFailsClosedOnUncertainty(
        string actor, string party, bool secondUnavailable, ApproverPolicyValidationStatus expected)
    {
        var clock = new Story54TimeProvider();
        var first = new ApproverPolicySource(ApproverPolicySourceKind.PredefinedParty, "party-a", null);
        var second = new ApproverPolicySource(ApproverPolicySourceKind.PredefinedParty, "party-b", null);
        var source = Substitute.For<ICurrentApproverEvidenceSource>();
        source.ReadAsync("tenant-a", first, "conversation-a", Arg.Any<CancellationToken>())
            .Returns(new[] { Candidate(first, "actor-a", "party-a", true, clock) });
        if (secondUnavailable)
        {
            source.ReadAsync("tenant-a", second, "conversation-a", Arg.Any<CancellationToken>())
                .ThrowsAsync(new InvalidOperationException("source-unavailable"));
        }
        else
        {
            source.ReadAsync("tenant-a", second, "conversation-a", Arg.Any<CancellationToken>())
                .Returns(new[] { Candidate(second, "actor-b", "party-b", true, clock) });
        }

        source.ConfirmAsync("tenant-a", Arg.Any<IReadOnlyList<CurrentApproverEvidence>>(), Arg.Any<CancellationToken>()).Returns(true);
        var resolver = new ProjectedApproverPolicyResolver(source, Substitute.For<IAgentDependencyAvailability>(), clock);
        var policy = new AgentApproverPolicy([first, second], ApproverPolicyBasisDisclosure.OperatorOnly);

        var result = await resolver.ResolveForActorAsync("tenant-a", policy, new(actor, party, "conversation-a"), CancellationToken.None);

        ApproverPolicyVerdict.EvaluateAction(policy, result).ShouldBe(expected);
    }

    /// <summary>Verifies that earlier configuration candidate expiring during alater source read is unavailable.</summary>
    [Fact]
    public async Task EarlierConfigurationCandidateExpiringDuringALaterSourceReadIsUnavailable()
    {
        var clock = new Story54TimeProvider();
        var first = new ApproverPolicySource(ApproverPolicySourceKind.TenantRole, null, "First");
        var second = new ApproverPolicySource(ApproverPolicySourceKind.TenantRole, null, "Second");
        var source = Substitute.For<ICurrentApproverEvidenceSource>();
        source.ReadAsync("tenant-a", first, null, Arg.Any<CancellationToken>()).Returns(new[] { Candidate(first, "actor-a", "party-a", true, clock) });
        source.ReadAsync("tenant-a", second, null, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            clock.Now = clock.Now.AddSeconds(10);
            return new[] { Candidate(second, "actor-b", "party-b", true, clock) };
        });
        source.ConfirmAsync("tenant-a", Arg.Any<IReadOnlyList<CurrentApproverEvidence>>(), Arg.Any<CancellationToken>()).Returns(true);
        var resolver = new ProjectedApproverPolicyResolver(source, Substitute.For<IAgentDependencyAvailability>(), clock);
        var result = await resolver.ResolveAsync("tenant-a", new([first, second], ApproverPolicyBasisDisclosure.OperatorOnly), CancellationToken.None);
        result.Sources.ShouldAllBe(item => item.Outcome == ApproverSourceOutcome.Unavailable);
    }

    /// <summary>Verifies that legacy caller and unknown source outcomes grant no authority.</summary>
    [Fact]
    public async Task LegacyCallerAndUnknownSourceOutcomesGrantNoAuthority()
    {
        var source = Substitute.For<ICurrentApproverEvidenceSource>();
        var resolver = new ProjectedApproverPolicyResolver(source, Substitute.For<IAgentDependencyAvailability>(), new Story54TimeProvider());
        var result = await resolver.ResolveAsync("tenant-a", new([new(ApproverPolicySourceKind.Caller, null, null)], ApproverPolicyBasisDisclosure.OperatorOnly), CancellationToken.None);
        result.Sources.Single().Outcome.ShouldBe(ApproverSourceOutcome.Unavailable);
        await source.DidNotReceive().ReadAsync(Arg.Any<string>(), Arg.Any<ApproverPolicySource>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies that query subject is resolved to the current stable actor before role comparison.</summary>
    [Theory]
    [InlineData("stable-actor", true)]
    [InlineData("substituted-actor", false)]
    public async Task QuerySubjectIsResolvedToTheCurrentStableActorBeforeRoleComparison(string resolvedActor, bool allowed)
    {
        var clock = new Story54TimeProvider();
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync("tenant-a", "authenticated-subject", Arg.Any<CancellationToken>()).Returns(
            new CurrentHumanActorEvidence("tenant-a", "authenticated-subject", resolvedActor, "party-a", 1, 1, clock.Now, clock.Now.AddSeconds(5)));
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        tenants.ReadAsync("tenant-a", false, Arg.Any<CancellationToken>()).Returns(new TenantAuthorityEvidence(
            "tenant-a", "tenants", 2, clock.Now, clock.Now.AddSeconds(5),
            [new(1, string.Empty, null, "TenantActive", true), new(2, "stable-actor", null, "Agents.Administrator", true)],
            SourceAggregateId: "tenant-a"));
        var reader = new ProjectedTenantAccessReader(tenants, Substitute.For<IAgentDependencyAvailability>(), clock, actors);
        var result = await reader.ReadAsync("tenant-a", "authenticated-subject", string.Empty, CancellationToken.None);
        result.Outcome.ShouldBe(allowed ? AgentInteractionGateOutcome.Satisfied : AgentInteractionGateOutcome.Unauthorized);
        if (allowed)
        {
            result.CurrentActor.ShouldNotBeNull().ActorId.ShouldBe("stable-actor");
        }
        else
        {
            result.CurrentActor.ShouldBeNull();
        }
    }

    /// <summary>Only a completed exact tenant authorization releases transient actor evidence to the gate.</summary>
    [Theory]
    [InlineData("current", true)]
    [InlineData("expired", false)]
    [InlineData("rollback", false)]
    [InlineData("revoked", false)]
    public async Task TenantActorEvidenceRequiresSuccessfulCompletionTimeAuthorization(string transition, bool allowed)
    {
        var clock = new Story54TimeProvider();
        var actor = Story54PartyIdentityFixture.Actor(clock);
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync("tenant-a", actor.Subject, Arg.Any<CancellationToken>()).Returns(actor);
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        tenants.ReadAsync("tenant-a", false, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            clock.Now = transition switch
            {
                "expired" => actor.ValidUntil,
                "rollback" => clock.Now.AddTicks(-1),
                _ => clock.Now,
            };
            return new TenantAuthorityEvidence("tenant-a", "tenants", 2, clock.Now, clock.Now.AddSeconds(5),
                [new(1, string.Empty, null, "TenantActive", true), new(2, actor.ActorId, "party-a", "User", transition != "revoked")],
                SourceAggregateId: "tenant-a");
        });

        var result = await new ProjectedTenantAccessReader(tenants, Substitute.For<IAgentDependencyAvailability>(), clock, actors)
            .ReadAsync("tenant-a", actor.Subject, "party-a", CancellationToken.None);

        result.Outcome.ShouldBe(allowed ? AgentInteractionGateOutcome.Satisfied : AgentInteractionGateOutcome.Unauthorized);
        result.CurrentActor.ShouldBe(allowed ? actor with { ValidUntil = clock.Now.AddSeconds(5) } : null);
    }

    /// <summary>Released evidence retains its exact correspondence and observation, bounded by both authority deadlines.</summary>
    [Theory]
    [InlineData(5, 60)]
    [InlineData(60, 5)]
    [InlineData(5, 5)]
    public async Task TenantAuthorizationCarriesTheEarlierActorOrTenantDeadline(int actorSeconds, int tenantSeconds)
    {
        var clock = new Story54TimeProvider();
        CurrentHumanActorEvidence actor = Story54PartyIdentityFixture.Actor(clock) with { ValidUntil = clock.Now.AddSeconds(actorSeconds) };
        DateTimeOffset expectedDeadline = clock.Now.AddSeconds(Math.Min(actorSeconds, tenantSeconds));
        var actors = Substitute.For<ICurrentHumanActorSource>();
        actors.ReadAsync("tenant-a", actor.Subject, Arg.Any<CancellationToken>()).Returns(actor);
        var tenants = Substitute.For<ICurrentTenantAuthoritySource>();
        tenants.ReadAsync("tenant-a", false, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            clock.Now = clock.Now.AddSeconds(1);
            return new TenantAuthorityEvidence("tenant-a", "tenants", 2, clock.Now, actor.ObservedAt.AddSeconds(tenantSeconds),
                [new(1, string.Empty, null, "TenantActive", true), new(2, actor.ActorId, actor.PartyId, "User", true)],
                SourceAggregateId: "tenant-a");
        });

        TenantAccessReadResult result = await new ProjectedTenantAccessReader(tenants,
            Substitute.For<IAgentDependencyAvailability>(), clock, actors)
            .ReadAsync("tenant-a", actor.Subject, actor.PartyId, CancellationToken.None);

        result.Outcome.ShouldBe(AgentInteractionGateOutcome.Satisfied);
        result.CurrentActor.ShouldBe(actor with { ValidUntil = expectedDeadline });
        actor.Subject.ShouldNotBe(actor.ActorId);
    }

    /// <summary>Verifies that null event lists, null items, default/non-UTC evaluation timestamps, and blank tenant/actor ids fail closed without throwing.</summary>
    [Theory]
    [InlineData("null-events")]
    [InlineData("null-item")]
    [InlineData("non-utc-now")]
    [InlineData("non-utc-not-before")]
    [InlineData("default-not-before")]
    [InlineData("blank-tenant")]
    [InlineData("blank-actor")]
    public void NullEventsOrNonUtcEvaluationTimestampsFailClosedInTenantAuthorityGrant(string scenario)
    {
        var clock = new Story54TimeProvider();
        string tenantId = scenario == "blank-tenant" ? "   " : "tenant-a";
        string actorId = scenario == "blank-actor" ? "   " : "actor-a";
        IReadOnlyList<TenantAuthorityEvent> events = scenario switch
        {
            "null-events" => null!,
            "null-item" => [new(1, string.Empty, null, "TenantActive", true), null!],
            _ => [new(1, string.Empty, null, "TenantActive", true), new(2, actorId, null, "Agents.Administrator", true)],
        };
        var evidence = new TenantAuthorityEvidence(tenantId, "tenants", 2, clock.Now, clock.Now.AddSeconds(5), events,
            SourceAggregateId: tenantId);
        DateTimeOffset now = scenario == "non-utc-now" ? clock.Now.ToOffset(TimeSpan.FromHours(2)) : clock.Now;
        DateTimeOffset? notBefore = scenario switch
        {
            "non-utc-not-before" => clock.Now.ToOffset(TimeSpan.FromHours(2)),
            "default-not-before" => default(DateTimeOffset),
            _ => clock.Now,
        };

        ProjectedTenantAccessReader.Grants(evidence, tenantId, actorId, "Agents.Administrator", null, false, now, notBefore).ShouldBeFalse();
    }

    /// <summary>Verifies that current human actor checks require non-default UTC evaluation boundaries.</summary>
    [Theory]
    [InlineData("non-utc-started")]
    [InlineData("non-utc-now")]
    [InlineData("default-started")]
    public void CurrentHumanActorEvidenceRejectsNonUtcEvaluationBounds(string scenario)
    {
        var clock = new Story54TimeProvider();
        var actor = new CurrentHumanActorEvidence("tenant-a", "subject", "actor-a", "party-a", 1, 1, clock.Now, clock.Now.AddSeconds(5));
        DateTimeOffset started = scenario switch
        {
            "non-utc-started" => clock.Now.ToOffset(TimeSpan.FromHours(1)),
            "default-started" => default,
            _ => clock.Now,
        };
        DateTimeOffset now = scenario == "non-utc-now" ? clock.Now.ToOffset(TimeSpan.FromHours(1)) : clock.Now;

        actor.IsCurrentFor("tenant-a", "subject", "party-a", started, now).ShouldBeFalse();
    }

    private static CurrentApproverEvidence Candidate(ApproverPolicySource source, string actor, string party, bool readAccess, Story54TimeProvider clock)
        => new(source, new("tenant-a", "subject", actor, party, 1, 1, clock.Now, clock.Now.AddSeconds(5)), "conversation-a", readAccess);
}
