namespace Hexalith.Agents.Server.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.AgentInteraction;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Contracts.AgentInteraction.Commands;
using Hexalith.Agents.Contracts.AgentInteraction.Events;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Server.Application.AgentInteractions;
using Hexalith.Agents.Server.Ports;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

/// <summary>
/// Tests for <see cref="AgentInteractionContextOrchestrator"/> (Story 2.3; AC1–AC4; AD-3, AD-11, AD-12, AD-14). Verify
/// that a loaded+fits read assembles a <c>Loaded</c> measurement and a dispatched <see cref="BuildAgentInteractionContext"/>
/// returning <c>ContextReady</c>; that oversized/stale/unauthorized/unavailable reads and a missing/disabled/invalid
/// budget map to the correct <c>ContextBlocked</c> reason; that a reader/measurer/catalog that throws fails closed (no
/// unhandled exception, no raw error text); that client-supplied measurement is discarded and reserved extensions are
/// stripped; that NO provider adapter / Conversations post / proposal is on the path; that the dispatched command and
/// returned result carry NO raw message text (AD-14); and that all-deferred defaults fail closed to
/// <c>ContextBlocked(ContextReadUnavailable)</c>.
/// </summary>
public sealed class AgentInteractionContextOrchestratorTests
{
    private const string TenantId = "acme";
    private const string AgentInteractionId = "interaction-001";
    private const string CallerPartyId = "party-001";
    private const string SourceConversationId = "conversation-001";
    private const string ActorUserId = "caller-user";
    private const string ProviderId = "openai";
    private const string ModelId = "gpt-4o";
    private const int ContextWindowTokenLimit = 128_000;
    private const int MaxOutputTokenLimit = 16_000;
    private const string SecretConversationText = "top-secret-conversation-body-do-not-leak";

    private static readonly DateTimeOffset _sampleCreatedAt = new(2026, 6, 24, 10, 0, 0, TimeSpan.Zero);

    private readonly IConversationContextReader _contextReader = Substitute.For<IConversationContextReader>();
    private readonly IConversationContextTokenMeasurer _tokenMeasurer = Substitute.For<IConversationContextTokenMeasurer>();
    private readonly IProviderCatalogReader _providerCatalogReader = Substitute.For<IProviderCatalogReader>();
    private readonly IAgentCommandDispatcher _dispatcher = Substitute.For<IAgentCommandDispatcher>();

    private AgentCommandIntent? _lastDispatched;

    private AgentInteractionContextOrchestrator Orchestrator => new(
        _contextReader,
        _tokenMeasurer,
        _providerCatalogReader,
        _dispatcher);

    // ===== Loaded + fits → ContextReady (AC2) =====

    [Fact]
    public async Task Loaded_and_fits_dispatches_a_loaded_measurement_and_returns_context_ready()
    {
        StubLoaded(tokenCount: 99_200);
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.AgentInteractionId.ShouldBe(AgentInteractionId);
        outcome.Status.ShouldBe(AgentInteractionStatus.ContextReady);

        AgentCommandIntent dispatched = LastDispatched().ShouldNotBeNull();
        dispatched.CommandType.ShouldBe(nameof(BuildAgentInteractionContext));
        dispatched.Domain.ShouldBe("agent-interaction");
        dispatched.AggregateId.ShouldBe(AgentInteractionId);

        AgentInteractionContextMeasurement measurement = DispatchedMeasurement();
        measurement.LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Loaded);
        measurement.FullContextTokenCount.ShouldBe(99_200);
        measurement.ContextWindowTokenLimit.ShouldBe(ContextWindowTokenLimit);
        measurement.ReservedOutputTokenCount.ShouldBe(MaxOutputTokenLimit);
        measurement.ApprovedBoundedBehavior.ShouldBeNull(); // V1 "full-conversation-v1" approves no bounded behavior
    }

    // ===== Oversized → ContextBlocked(ExceedsModelBudget) (AC3) =====

    [Fact]
    public async Task Oversized_full_context_returns_context_blocked()
    {
        StubLoaded(tokenCount: 99_201);
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().FullContextTokenCount.ShouldBe(99_201);
    }

    // ===== Stale / unauthorized / unavailable reads (AC1, AC3) =====

    [Fact]
    public async Task Stale_read_returns_context_blocked_context_not_fresh()
    {
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .Returns(new ConversationContextReadResult(AgentInteractionContextLoadOutcome.Stale, null, 0, false));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Stale);
    }

    [Theory]
    [InlineData(AgentInteractionContextLoadOutcome.Unauthorized, AgentInteractionContextBlockReason.ContextUnavailable)]
    [InlineData(AgentInteractionContextLoadOutcome.Unavailable, AgentInteractionContextBlockReason.ContextReadUnavailable)]
    public async Task FailedReadsRecordTheSafeReason(
        AgentInteractionContextLoadOutcome loadOutcome, AgentInteractionContextBlockReason reason)
    {
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .Returns(new ConversationContextReadResult(loadOutcome, null, 0, false));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        AgentCommandIntent dispatched = LastDispatched().ShouldNotBeNull();
        var command = JsonSerializer.Deserialize<BuildAgentInteractionContext>(dispatched.Payload).ShouldNotBeNull();
        command.Measurement.LoadOutcome.ShouldBe(loadOutcome);

        AgentInteractionState state = AuthorizedState();
        DomainResult decision = AgentInteractionAggregate.Handle(command, state, dispatched.ToFixtureEnvelope());
        state.Apply(decision.Events.Single().ShouldBeOfType<AgentInteractionContextBlocked>());
        var view = AgentInteractionAuditInspection.GetContextEvidence(state, isAuthorized: true).Evidence.ShouldNotBeNull();
        view.BlockReason.ShouldBe(reason);
        view.Evidence.ShouldNotBeNull().Mode.ShouldBe(AgentInteractionContextMode.Blocked);
        view.Evidence.AvailableContextTokenBudget.ShouldBeNull();
    }

    // ===== Budget unobtainable / invalid → ContextBlocked(ModelBudgetUnavailable) (AC2, AC3) =====

    [Fact]
    public async Task Missing_catalog_entry_returns_context_blocked_with_a_zeroed_budget()
    {
        StubLoaded(tokenCount: 1_000);
        _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.EntryNotFound, null) { SourceTenantId = TenantId, SourceProviderId = ProviderId, SourceModelId = ModelId });
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0); // zeroed budget → ModelBudgetUnavailable
    }

    [Fact]
    public async Task Disabled_or_non_text_capable_entry_returns_context_blocked()
    {
        StubLoaded(tokenCount: 1_000);
        _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.Success, Entry(supportsTextGeneration: false)) { SourceTenantId = TenantId });
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
    }

    [Fact]
    public async Task Token_measurement_unavailable_returns_context_blocked_model_budget_unavailable()
    {
        StubLoaded(tokenCount: 1_000);
        _tokenMeasurer.MeasurePayloadAsync(Arg.Any<string>(), ProviderId, ModelId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ConversationContextTokenMeasurement.NotAvailable);
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
    }

    [Fact]
    public async Task Empty_provider_or_model_id_short_circuits_to_context_blocked_without_reading_the_catalog()
    {
        // A snapshot that recorded no provider/model id cannot have a budget — the orchestrator must fail closed to a
        // zeroed budget WITHOUT calling the catalog (no needless cross-tenant read; AC2/AD-9).
        SetTimeline([new(SecretConversationText, _sampleCreatedAt)]);
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(providerId: ""), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0); // zeroed budget → ModelBudgetUnavailable
        await _providerCatalogReader.DidNotReceive().GetEntryAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_loaded_read_with_a_null_messages_payload_is_a_degraded_read_failing_closed_to_unavailable()
    {
        // A reader that reports Loaded but hands back no messages is a degraded/contract-violating read — the orchestrator
        // must NOT proceed to measure a null payload; it fails closed to Unavailable (FR-21; AD-12).
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .Returns(new ConversationContextReadResult(AgentInteractionContextLoadOutcome.Loaded, null, 0, true));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Unavailable);
        AssertTokenizerWasNotCalled();
    }

    // ===== Fail closed on throw (AC1, AC3; AD-14) =====

    [Fact]
    public async Task A_context_reader_that_throws_fails_closed_without_an_unhandled_exception_or_raw_error()
    {
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("conversations transport blew up: secret-bearing detail"));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Unavailable);

        // AD-14: no raw error text crosses the boundary.
        JsonSerializer.Serialize(outcome).ShouldNotContain("secret-bearing detail");
        JsonSerializer.Serialize(DispatchedMeasurement()).ShouldNotContain("secret-bearing detail");
    }

    [Fact]
    public async Task A_token_measurer_that_throws_fails_closed_to_context_blocked()
    {
        StubLoaded(tokenCount: 1_000);
        _tokenMeasurer.MeasurePayloadAsync(Arg.Any<string>(), ProviderId, ModelId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("tokenizer blew up"));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
    }

    [Fact]
    public async Task A_provider_catalog_reader_that_throws_fails_closed_to_context_blocked()
    {
        StubLoaded(tokenCount: 1_000);
        _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("catalog projection blew up"));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
    }

    [Fact]
    public async Task A_genuine_cancellation_propagates_and_no_command_is_dispatched()
    {
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());
        CaptureDispatch();

        await Should.ThrowAsync<OperationCanceledException>(
            async () => await Orchestrator.ExecuteAsync(Request(), CancellationToken.None));

        await _dispatcher.DidNotReceive().DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>());
    }

    // ===== Trust model: client measurement discarded, reserved extensions stripped (AC3) =====

    [Fact]
    public async Task Strips_client_forged_reserved_extensions_and_preserves_benign_ones()
    {
        StubLoaded(tokenCount: 1_000);
        CaptureDispatch();

        var clientExtensions = new Dictionary<string, string>
        {
            ["actor:agentsAdmin"] = "true",
            ["provider:selectionValidation"] = "Valid",
            ["approver:policyValidation"] = "Valid",
            ["party:linkValidation"] = "Valid",
            ["trace"] = "abc-123",
        };

        await Orchestrator.ExecuteAsync(Request(clientExtensions: clientExtensions), CancellationToken.None);

        AgentCommandIntent dispatched = LastDispatched().ShouldNotBeNull();
        dispatched.Extensions.ShouldNotBeNull();
        dispatched.Extensions.ShouldNotContainKey("actor:agentsAdmin");
        dispatched.Extensions.ShouldNotContainKey("provider:selectionValidation");
        dispatched.Extensions.ShouldNotContainKey("approver:policyValidation");
        dispatched.Extensions.ShouldNotContainKey("party:linkValidation");
        dispatched.Extensions["trace"].ShouldBe("abc-123");
    }

    [Fact]
    public async Task Builds_the_envelope_with_the_trusted_scope_from_the_request()
    {
        StubLoaded(tokenCount: 1_000);
        CaptureDispatch();

        await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        AgentCommandIntent dispatched = LastDispatched().ShouldNotBeNull();
        dispatched.TenantId.ShouldBe(TenantId);
        dispatched.MessageId.ShouldBe("msg-1");
        dispatched.CorrelationId.ShouldBe("corr-1");
        dispatched.UserId.ShouldBe(ActorUserId);
        dispatched.CausationId.ShouldBeNull();
    }

    // ===== No side effects (AC3) =====

    [Fact]
    public async Task Only_reads_and_one_context_dispatch_no_provider_invocation_or_conversation_post()
    {
        StubLoaded(tokenCount: 1_000);
        CaptureDispatch();

        await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        // The orchestrator's only collaborators are read ports + the command dispatcher — there is structurally no
        // provider adapter, no IConversationClient.AppendMessageAsync, and no proposal creation on this path (AC3). The
        // conversation seam is a READ (IConversationContextReader.ReadAsync), and exactly one context command is dispatched.
        await _contextReader.Received(1).ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>());
        await _dispatcher.Received(1).DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>());
        LastDispatched().ShouldNotBeNull().CommandType.ShouldBe(nameof(BuildAgentInteractionContext));
    }

    // ===== Raw content never crosses the boundary (AD-14) =====

    [Fact]
    public async Task The_dispatched_command_and_returned_result_carry_no_raw_message_text()
    {
        StubLoaded(tokenCount: 1_000); // the loaded messages carry SecretConversationText
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        // The raw conversation text is used only transiently for measurement and then discarded — it must appear nowhere
        // on the dispatched command/envelope or the returned outcome.
        JsonSerializer.Serialize(outcome).ShouldNotContain(SecretConversationText);
        System.Text.Encoding.UTF8.GetString(LastDispatched()!.Payload).ShouldNotContain(SecretConversationText);
        JsonSerializer.Serialize(DispatchedMeasurement()).ShouldNotContain(SecretConversationText);
    }

    // ===== Cross-seam: the dispatched context command drives the real pure aggregate to the same decision =====

    [Fact]
    public async Task End_to_end_the_dispatched_context_command_drives_the_aggregate_to_the_same_decision()
    {
        StubLoaded(tokenCount: 500_000); // oversized → ContextBlocked
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        AgentCommandIntent dispatched = LastDispatched().ShouldNotBeNull();
        var command = JsonSerializer.Deserialize<BuildAgentInteractionContext>(dispatched.Payload)!;

        AgentInteractionState state = AuthorizedState();
        DomainResult result = AgentInteractionAggregate.Handle(command, state, dispatched.ToFixtureEnvelope());

        AgentInteractionContextBlocked blocked = result.Events[0].ShouldBeOfType<AgentInteractionContextBlocked>();
        blocked.Reason.ShouldBe(AgentInteractionContextBlockReason.ExceedsModelBudget);
        state.Apply(blocked);
        state.ContextEvidence.ShouldNotBeNull().Mode.ShouldBe(AgentInteractionContextMode.Blocked);
        state.ContextEvidence.SafetyMarginTokenCount.ShouldBe(12_800);
        state.ContextEvidence.AvailableContextTokenBudget.ShouldBe(99_200);
        // The orchestrator's returned status and the aggregate's recorded decision agree (shared policy — no drift).
        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
    }

    private static AgentInteractionState AuthorizedState()
    {
        var state = new AgentInteractionState();
        state.Apply(new InteractionRequested(
            AgentInteractionId, "hexa", CallerPartyId, SourceConversationId, SampleSnapshot(), "prompt", "idem"));
        state.Apply(new AgentInteractionAuthorized(AgentInteractionId));
        return state;
    }

    // ===== All-deferred defaults fail closed to ContextBlocked(ContextReadUnavailable) (AC1; FR-21) =====

    [Fact]
    public async Task All_deferred_defaults_fail_closed_to_context_blocked()
    {
        var dispatcher = Substitute.For<IAgentCommandDispatcher>();
        AgentCommandIntent? captured = null;
        _ = dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(e => captured = e), Arg.Any<CancellationToken>());

        var orchestrator = new AgentInteractionContextOrchestrator(
            new DeferredConversationContextReader(),
            new DeferredConversationContextTokenMeasurer(),
            new DeferredProviderCatalogReader(),
            dispatcher);

        AgentInteractionContextOutcomeResult outcome = await orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        await dispatcher.Received(1).DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>());
        var command = JsonSerializer.Deserialize<BuildAgentInteractionContext>(captured!.Payload)!;
        command.Measurement.LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Unavailable);
    }

    [Theory]
    [InlineData(false, 1, AgentInteractionContextLoadOutcome.Stale)]
    [InlineData(true, 0, AgentInteractionContextLoadOutcome.Unavailable)]
    [InlineData(true, 2, AgentInteractionContextLoadOutcome.Unavailable)]
    public async Task InconsistentTimelineBlocksBeforeMeasurement(bool fresh, int reportedCount, AgentInteractionContextLoadOutcome expected)
    {
        IReadOnlyList<ConversationContextMessage> messages = [new(SecretConversationText, _sampleCreatedAt)];
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .Returns(new ConversationContextReadResult(AgentInteractionContextLoadOutcome.Loaded, messages, reportedCount, fresh));
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().LoadOutcome.ShouldBe(expected);
        DispatchedMeasurement().MessageCount.ShouldBe(0);
        AssertTokenizerWasNotCalled();
        await _providerCatalogReader.DidNotReceiveWithAnyArgs().GetEntryAsync(default!, default!, default!, default);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, null)]
    [InlineData(false, "")]
    [InlineData(false, "   ")]
    public async Task MissingMessageTextBlocksBeforeMeasurement(bool missingMessage, string? text)
    {
        ConversationContextMessage[] messages = [missingMessage ? null! : new(text!, _sampleCreatedAt)];
        _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .Returns(new ConversationContextReadResult(AgentInteractionContextLoadOutcome.Loaded, messages, 1, true));
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Unavailable);
        AssertTokenizerWasNotCalled();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task InvalidTokenMeasurementCannotProduceAReadyContextForANonemptyTimeline(int tokens)
    {
        StubLoaded(tokenCount: tokens);
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().FullContextTokenCount.ShouldBe(0);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
        DispatchedMeasurement().ProviderCapabilityVersion.ShouldBe(0);
    }

    [Theory]
    [InlineData("OpenAI", ModelId)]
    [InlineData(ProviderId, "GPT-4o")]
    public async Task CatalogBudgetMustIdentifyTheRequestedProviderAndModel(string provider, string model)
    {
        StubLoaded(tokenCount: 10);
        SetCatalogEntry(Entry(true) with { ProviderId = provider, ModelId = model });
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ProviderCapabilityVersion.ShouldBe(0);
        AssertTokenizerWasNotCalled();
    }

    [Theory]
    [InlineData(ProviderModelStatus.Disabled, ProviderConfigurationState.Configured, true, true)]
    [InlineData(ProviderModelStatus.Enabled, ProviderConfigurationState.NotConfigured, true, true)]
    [InlineData(ProviderModelStatus.Enabled, ProviderConfigurationState.Configured, false, true)]
    [InlineData(ProviderModelStatus.Enabled, ProviderConfigurationState.Configured, true, false)]
    public async Task InspectableButIneligibleCatalogEntriesCannotSupplyABudget(
        ProviderModelStatus lifecycle, ProviderConfigurationState configuration, bool selectable, bool priced)
    {
        StubLoaded(tokenCount: 10);
        ProviderCatalogEntryView entry = Entry(true);
        SetCatalogEntry(entry with
        {
            Status = lifecycle,
            ConfigurationState = configuration,
            IsSelectableForNewActiveUse = selectable,
            Pricing = priced ? entry.Pricing : null,
        });
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);

        outcome.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
        AssertTokenizerWasNotCalled();
    }

    [Theory]
    [InlineData(0, 2, false)]
    [InlineData(2, 1, false)]
    [InlineData(2, 2, true)]
    [InlineData(2, 3, true)]
    public async Task SnapshotFloorGovernsAdmissionAndReplay(int snapshotVersion, int liveVersion, bool ready)
    {
        StubLoaded(tokenCount: 10);
        SetCatalogEntry(Entry(true) with { CapabilityVersion = liveVersion });
        CaptureDispatch();

        AgentInteractionContextOutcomeResult outcome = await Orchestrator.ExecuteAsync(
            Request() with { ProviderCapabilityVersion = snapshotVersion }, CancellationToken.None);

        AgentCommandIntent dispatch = LastDispatched().ShouldNotBeNull();
        var command = JsonSerializer.Deserialize<BuildAgentInteractionContext>(dispatch.Payload)!;
        var state = new AgentInteractionState();
        var requested = new InteractionRequested(AgentInteractionId, "hexa", CallerPartyId, SourceConversationId,
            SampleSnapshot() with { ProviderCapabilityVersion = snapshotVersion }, "prompt", "idem");
        var authorized = new AgentInteractionAuthorized(AgentInteractionId);
        state.Apply(requested);
        state.Apply(authorized);
        DomainResult result = AgentInteractionAggregate.Handle(command, state, dispatch.ToFixtureEnvelope());

        if (ready)
        {
            AgentInteractionContextReady recorded = result.Events.Single().ShouldBeOfType<AgentInteractionContextReady>();
            state = new AgentInteractionState();
            state.Apply(requested);
            state.Apply(authorized);
            state.Apply(JsonSerializer.Deserialize<AgentInteractionContextReady>(JsonSerializer.Serialize(recorded))!);
            AgentInteractionContextEvidence evidence = state.ContextEvidence.ShouldNotBeNull();
            evidence.ProviderCapabilityVersion.ShouldBe(liveVersion);
            evidence.FullContextTokenCount.ShouldBe(10);
            evidence.MessageCount.ShouldBe(1);
            _ = _tokenMeasurer.Received(1).MeasurePayloadAsync(
                SecretConversationText + Environment.NewLine, ProviderId, ModelId, liveVersion, CancellationToken.None);
            state.Status.ShouldBe(AgentInteractionStatus.ContextReady);
        }
        else
        {
            AssertTokenizerWasNotCalled();
            command.Measurement.FullContextTokenCount.ShouldBe(0);
            state.Apply(result.Events.Single().ShouldBeOfType<AgentInteractionContextBlocked>());
            state.ContextBlockReason.ShouldBe(AgentInteractionContextBlockReason.ModelBudgetUnavailable);
            state.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        }

        outcome.Status.ShouldBe(state.Status);
    }

    [Fact]
    public async Task PersistedFloorOverridesAnOlderRequestSnapshot()
    {
        StubLoaded(tokenCount: 10);
        CaptureDispatch();
        AgentInteractionContextOutcomeResult submitted = await Orchestrator.ExecuteAsync(Request(), CancellationToken.None);
        submitted.Status.ShouldBe(AgentInteractionStatus.ContextReady);

        AgentCommandIntent dispatch = LastDispatched().ShouldNotBeNull();
        var command = JsonSerializer.Deserialize<BuildAgentInteractionContext>(dispatch.Payload)!;
        var state = new AgentInteractionState();
        state.Apply(new InteractionRequested(AgentInteractionId, "hexa", CallerPartyId, SourceConversationId,
            SampleSnapshot() with { ProviderCapabilityVersion = 2 }, "prompt", "idem"));
        state.Apply(new AgentInteractionAuthorized(AgentInteractionId));

        DomainResult result = AgentInteractionAggregate.Handle(command, state, dispatch.ToFixtureEnvelope());
        state.Apply(result.Events.Single().ShouldBeOfType<AgentInteractionContextBlocked>());
        state.Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        state.ContextBlockReason.ShouldBe(AgentInteractionContextBlockReason.ModelBudgetUnavailable);
    }

    [Fact]
    public async Task UnusableOutputAllowanceBlocksBeforeSendingContentToTokenizer()
    {
        StubLoaded(tokenCount: 10);
        SetCatalogEntry(Entry(true) with { MaxOutputTokenLimit = ContextWindowTokenLimit });
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextBlocked);

        DispatchedMeasurement().FullContextTokenCount.ShouldBe(0);
        AssertTokenizerWasNotCalled();
    }

    [Fact]
    public async Task MissingTimestampBlocksBeforeCatalogAndTokenizer()
    {
        SetTimeline([new(SecretConversationText, default)]);
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextBlocked);

        DispatchedMeasurement().LoadOutcome.ShouldBe(AgentInteractionContextLoadOutcome.Unavailable);
        _ = _providerCatalogReader.DidNotReceiveWithAnyArgs().GetEntryAsync(default!, default!, default!, default);
        AssertTokenizerWasNotCalled();
    }

    [Fact]
    public async Task MeasuresTheSortedProviderPayloadAtTheAdmittedVersion()
    {
        SetTimeline([new("later", _sampleCreatedAt.AddMinutes(1)), new(SecretConversationText, _sampleCreatedAt)]);
        SetCatalogEntry(Entry(true) with { CapabilityVersion = 3 });
        string payload = $"{SecretConversationText}{Environment.NewLine}later{Environment.NewLine}";
        _tokenMeasurer.MeasurePayloadAsync(payload, ProviderId, ModelId, 3, CancellationToken.None)
            .Returns(new ConversationContextTokenMeasurement(true, 17));
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextReady);

        Received.InOrder(() =>
        {
            _ = _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", CancellationToken.None);
            _ = _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, CancellationToken.None);
            _ = _tokenMeasurer.MeasurePayloadAsync(payload, ProviderId, ModelId, 3, CancellationToken.None);
        });
        _ = _tokenMeasurer.DidNotReceiveWithAnyArgs().MeasureAsync(default!, default!, default!, default);
        DispatchedMeasurement().FullContextTokenCount.ShouldBe(17);
        DispatchedMeasurement().MessageCount.ShouldBe(2);
        JsonSerializer.Serialize(DispatchedMeasurement()).ShouldNotContain(SecretConversationText);
    }

    [Fact]
    public async Task ExactZeroTokensCanAdmitAnEmptyTimeline()
    {
        SetTimeline([]);
        SetCatalogEntry(Entry(true));
        _tokenMeasurer.MeasurePayloadAsync(string.Empty, ProviderId, ModelId, 1, CancellationToken.None)
            .Returns(new ConversationContextTokenMeasurement(true, 0));
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextReady);
        DispatchedMeasurement().FullContextTokenCount.ShouldBe(0);
        DispatchedMeasurement().MessageCount.ShouldBe(0);
    }

    [Fact]
    public async Task TimelineOnlyTokenizerCannotAuthorizeContextReadiness()
    {
        SetTimeline([new(SecretConversationText, _sampleCreatedAt)]);
        SetCatalogEntry(Entry(true));
        CaptureDispatch();
        var orchestrator = new AgentInteractionContextOrchestrator(
            _contextReader, new TimelineOnlyConversationContextTokenMeasurer(), _providerCatalogReader, _dispatcher);

        (await orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextBlocked);
        DispatchedMeasurement().FullContextTokenCount.ShouldBe(0);
        DispatchedMeasurement().ProviderCapabilityVersion.ShouldBe(0);
    }

    [Theory]
    [InlineData("conversation")]
    [InlineData("catalog")]
    [InlineData("tokenizer")]
    public async Task ADependencyReturningAfterCancellationCannotAdvanceReadiness(string boundary)
    {
        StubLoaded(tokenCount: 10);
        using var cancellation = new CancellationTokenSource();
        CancellationToken ct = cancellation.Token;
        if (boundary == "conversation")
        {
            _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", ct)
                .Returns(_ =>
                {
                    cancellation.Cancel();
                    return new ConversationContextReadResult(AgentInteractionContextLoadOutcome.Loaded, [], 0, true);
                });
        }
        else if (boundary == "catalog")
        {
            _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, ct)
                .Returns(_ =>
                {
                    cancellation.Cancel();
                    return new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.Success, Entry(true)) { SourceTenantId = TenantId };
                });
        }
        else
        {
            _tokenMeasurer.MeasurePayloadAsync(Arg.Any<string>(), ProviderId, ModelId, 1, ct)
                .Returns(_ =>
                {
                    cancellation.Cancel();
                    return new ConversationContextTokenMeasurement(true, 10);
                });
        }

        await Should.ThrowAsync<OperationCanceledException>(() => Orchestrator.ExecuteAsync(Request(), ct));

        _ = _dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);
        if (boundary == "conversation")
        {
            _ = _providerCatalogReader.DidNotReceiveWithAnyArgs().GetEntryAsync(default!, default!, default!, default);
        }

        if (boundary != "tokenizer")
        {
            AssertTokenizerWasNotCalled();
        }
    }

    [Fact]
    public async Task CatalogTimeoutBlocksWithoutSendingConversationTextToTokenizer()
    {
        StubLoaded(tokenCount: 10);
        _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, CancellationToken.None)
            .ThrowsAsync(new TaskCanceledException("catalog timeout"));
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextBlocked);

        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
        DispatchedMeasurement().ProviderCapabilityVersion.ShouldBe(0);
        AssertTokenizerWasNotCalled();
    }

    [Fact]
    public async Task AnExplicitTokenizerCancellationDoesNotDispatchAContextDecision()
    {
        StubLoaded(tokenCount: 10);
        _tokenMeasurer.MeasurePayloadAsync(Arg.Any<string>(), ProviderId, ModelId, 1, CancellationToken.None)
            .ThrowsAsync(new OperationCanceledException());

        await Should.ThrowAsync<OperationCanceledException>(() => Orchestrator.ExecuteAsync(Request(), CancellationToken.None));

        _ = _dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);
    }

    [Fact]
    public async Task NullExactMeasurementCannotSupplyABudget()
    {
        StubLoaded(tokenCount: 10);
        _tokenMeasurer.MeasurePayloadAsync(Arg.Any<string>(), ProviderId, ModelId, 1, CancellationToken.None)
            .Returns(Task.FromResult<ConversationContextTokenMeasurement>(null!));
        CaptureDispatch();

        (await Orchestrator.ExecuteAsync(Request(), CancellationToken.None)).Status.ShouldBe(AgentInteractionStatus.ContextBlocked);

        DispatchedMeasurement().FullContextTokenCount.ShouldBe(0);
        DispatchedMeasurement().ContextWindowTokenLimit.ShouldBe(0);
        DispatchedMeasurement().ProviderCapabilityVersion.ShouldBe(0);
    }

    private void AssertTokenizerWasNotCalled()
    {
        _ = _tokenMeasurer.DidNotReceiveWithAnyArgs().MeasureAsync(default!, default!, default!, default);
        _ = _tokenMeasurer.DidNotReceiveWithAnyArgs().MeasurePayloadAsync(default!, default!, default!, default, default);
    }

    private void SetTimeline(IReadOnlyList<ConversationContextMessage> messages)
        => _contextReader.ReadAsync(TenantId, SourceConversationId, CallerPartyId, ActorUserId, "corr-1", Arg.Any<CancellationToken>())
            .Returns(new ConversationContextReadResult(AgentInteractionContextLoadOutcome.Loaded, messages, messages.Count, true));

    private void SetCatalogEntry(ProviderCatalogEntryView entry)
        => _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.Success, entry) { SourceTenantId = TenantId });

    // ===== Helpers =====

    private void StubLoaded(int tokenCount)
    {
        SetTimeline([new(SecretConversationText, _sampleCreatedAt)]);
        _tokenMeasurer.MeasurePayloadAsync(Arg.Any<string>(), ProviderId, ModelId, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new ConversationContextTokenMeasurement(true, tokenCount));
        _providerCatalogReader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.Success, Entry(supportsTextGeneration: true)) { SourceTenantId = TenantId });
    }

    private static ProviderCatalogEntryView Entry(bool supportsTextGeneration)
        => new(
            ProviderId,
            ModelId,
            "OpenAI GPT-4o",
            ProviderModelStatus.Enabled,
            supportsTextGeneration,
            ContextWindowTokenLimit,
            MaxOutputTokenLimit,
            new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.Streaming,
            ProviderConfigurationState.Configured,
            "cfg-openai-gpt4o",
            IsSelectableForNewActiveUse: true,
            CapabilityVersion: 1,
            new ProviderModelPricing("USD", 0.002m, 0.008m, 1));

    private static AgentInteractionSnapshot SampleSnapshot()
        => new(
            ConfigurationVersion: 3,
            InstructionsVersion: 2,
            AgentResponseMode.Automatic,
            ApproverPolicyVersion: 1,
            ProviderId,
            ModelId,
            ProviderCapabilityVersion: 1,
            ContentSafetyPolicyVersion: 1,
            AgentInteractionSnapshot.DefaultContextPolicyReference);

    private static AgentInteractionContextRequest Request(
        IReadOnlyDictionary<string, string>? clientExtensions = null,
        string providerId = ProviderId,
        string modelId = ModelId)
        => new(
            MessageId: "msg-1",
            CorrelationId: "corr-1",
            TenantId,
            AgentInteractionId,
            SourceConversationId,
            CallerPartyId,
            providerId,
            modelId,
            ProviderCapabilityVersion: 1,
            AgentInteractionSnapshot.DefaultContextPolicyReference,
            ActorUserId,
            ClientCorrelationId: "client-corr-1",
            clientExtensions);

    private void CaptureDispatch()
        => _dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(e => _lastDispatched = e), Arg.Any<CancellationToken>());

    private AgentCommandIntent? LastDispatched() => _lastDispatched;

    private AgentInteractionContextMeasurement DispatchedMeasurement()
        => JsonSerializer.Deserialize<BuildAgentInteractionContext>(LastDispatched()!.Payload)!.Measurement;
}
