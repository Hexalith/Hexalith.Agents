namespace Hexalith.Agents.Server.Tests;

using System.Text.Json;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Contracts.AgentInteraction.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.Server.Application.AgentInteractions;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.Agents.TenantProviderEnablement;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

/// <summary>
/// Story 5.4 provenance regressions proving every <see cref="IProviderCatalogReader"/> consumer verifies returned
/// tenant and entry identity rather than trusting read keys.
/// </summary>
public sealed class ProviderCatalogReadProvenanceTests
{
    private const string TenantId = "tenant-a";
    private const string ForeignTenantId = "tenant-b";
    private const string AgentId = "hexa";
    private const string ProviderId = "openai";
    private const string ModelId = "gpt-4o";
    private const string StoreName = "statestore";

    [Theory]
    [InlineData("success", ProviderCatalogInspectionStatus.Success, TenantId)]
    [InlineData("hidden", ProviderCatalogInspectionStatus.EntryNotFound, TenantId)]
    [InlineData("platform-missing", ProviderCatalogInspectionStatus.EntryNotFound, TenantId)]
    [InlineData("unauthorized", ProviderCatalogInspectionStatus.NotAuthorized, null)]
    [InlineData("stale-tenant", ProviderCatalogInspectionStatus.Unavailable, null)]
    public async Task ProjectedReaderStampsSourceTenantOnlyOnVerifiedSuccessOrNotFound(
        string scenario,
        ProviderCatalogInspectionStatus expectedStatus,
        string? expectedSourceTenant)
    {
        var clock = new Story54TimeProvider();
        var store = new FakeReadModelStore();
        string entryId = ProviderCatalogIdentity.EntryId(ProviderId, ModelId);
        ProviderDataHandlingRecord terms = new(30, false, ["EU"], "terms-v1", 1, clock.Now);

        if (scenario != "platform-missing")
        {
            store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId), new ProviderCatalogReadModel
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                CatalogId = ProviderCatalogIdentity.PlatformTenantId,
                Entries = [ValidEntry(terms: terms)],
                StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal) { [entryId] = 1 },
            });
        }

        var tenant = new TenantProviderEnablementReadModel { LastSequenceNumber = scenario == "success" ? 2 : 1 };
        tenant.State.Apply(new TenantProviderModelEnablementSet(
            TenantId, ProviderId, ModelId, Enabled: scenario != "hidden", Revision: 1, "operator", null));
        if (scenario == "success")
        {
            tenant.State.Apply(new ProviderDataHandlingDecided(
                TenantId, ProviderId, ModelId, true, "approved", 2, "admin",
                "TenantAgentAdministrator", terms, clock.Now));
        }

        store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), tenant);

        IAgentAdministrationContextProvider context = Substitute.For<IAgentAdministrationContextProvider>();
        context.GetContextAsync(false, Arg.Any<CancellationToken>()).Returns(
            scenario == "unauthorized"
                ? AgentAdministrationContext.Anonymous
                : new AgentAdministrationContext(TenantId, "admin", IsAgentsAdmin: true));

        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            StreamReadRequest request = call.Arg<StreamReadRequest>();
            if (scenario == "platform-missing" && request.Domain == ProviderCatalogAggregate.Domain)
            {
                throw new EventStoreGatewayException(404, "Not Found", reasonCode: StreamReplayReasonCodes.MissingStream);
            }

            long latest = request.Domain == TenantProviderEnablementAggregate.Domain
                ? scenario == "stale-tenant" ? 2 : scenario == "success" ? 2 : 1
                : 1;
            return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                new StreamReadMetadata(0, null, null, latest, 0, false, null));
        });

        var reader = new ProjectedProviderCatalogReader(
            store, Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }), context, gateway, clock);

        ProviderCatalogEntryReadResult result = await reader.GetEntryAsync(TenantId, ProviderId, ModelId, CancellationToken.None);

        result.Status.ShouldBe(expectedStatus);
        result.SourceTenantId.ShouldBe(expectedSourceTenant);
        result.SourceProviderId.ShouldBe(expectedSourceTenant is null ? null : ProviderId);
        result.SourceModelId.ShouldBe(expectedSourceTenant is null ? null : ModelId);
    }

    [Theory]
    [InlineData("missing-tenant", true, null, ProviderId, ModelId, AgentInteractionGateOutcome.Unavailable)]
    [InlineData("foreign-tenant", true, ForeignTenantId, ProviderId, ModelId, AgentInteractionGateOutcome.Unavailable)]
    [InlineData("wrong-provider", true, TenantId, "anthropic", ModelId, AgentInteractionGateOutcome.Unavailable)]
    [InlineData("wrong-model", true, TenantId, ProviderId, "gpt-other", AgentInteractionGateOutcome.Unavailable)]
    [InlineData("wrong-model-disabled", false, TenantId, ProviderId, "gpt-other", AgentInteractionGateOutcome.Unavailable)]
    [InlineData("exact-selectable", true, TenantId, ProviderId, ModelId, AgentInteractionGateOutcome.Satisfied)]
    [InlineData("exact-disabled", false, TenantId, ProviderId, ModelId, AgentInteractionGateOutcome.Disabled)]
    public async Task InteractionGateRequiresVerifiedCatalogEntryProvenanceOnSuccess(
        string scenario,
        bool selectable,
        string? sourceTenantId,
        string returnedProviderId,
        string returnedModelId,
        AgentInteractionGateOutcome expectedOutcome)
    {
        _ = scenario;
        var result = new ProviderCatalogEntryReadResult(
            ProviderCatalogInspectionStatus.Success,
            ValidEntry(returnedProviderId, returnedModelId, selectable: selectable))
        {
            SourceTenantId = sourceTenantId,
        };

        EvaluateAgentInteractionGate dispatched = await RunGateAsync(result);

        dispatched.Verdicts.Single(item => item.Check == AgentInteractionGateCheck.ProviderModelReadiness)
            .Outcome.ShouldBe(expectedOutcome);
    }

    [Theory]
    [InlineData(null, ProviderId, ModelId, false, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(ForeignTenantId, ProviderId, ModelId, false, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(TenantId, null, ModelId, false, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(TenantId, "anthropic", ModelId, false, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(TenantId, ProviderId, null, false, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(TenantId, ProviderId, "gpt-other", false, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(TenantId, ProviderId, ModelId, true, AgentInteractionGateOutcome.Unavailable)]
    [InlineData(TenantId, ProviderId, ModelId, false, AgentInteractionGateOutcome.Missing)]
    public async Task InteractionGateRequiresVerifiedProvenanceOnEntryNotFound(
        string? sourceTenantId,
        string? sourceProviderId,
        string? sourceModelId,
        bool includeUnexpectedEntry,
        AgentInteractionGateOutcome expectedOutcome)
    {
        var result = new ProviderCatalogEntryReadResult(
            ProviderCatalogInspectionStatus.EntryNotFound,
            includeUnexpectedEntry ? ValidEntry() : null)
        {
            SourceTenantId = sourceTenantId,
            SourceProviderId = sourceProviderId,
            SourceModelId = sourceModelId,
        };

        EvaluateAgentInteractionGate dispatched = await RunGateAsync(result);

        dispatched.Verdicts.Single(item => item.Check == AgentInteractionGateCheck.ProviderModelReadiness)
            .Outcome.ShouldBe(expectedOutcome);
    }

    [Theory]
    [InlineData("missing-tenant", ProviderCatalogInspectionStatus.Success, null, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("foreign-tenant", ProviderCatalogInspectionStatus.Success, ForeignTenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("wrong-provider", ProviderCatalogInspectionStatus.Success, TenantId, "anthropic", ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("wrong-model", ProviderCatalogInspectionStatus.Success, TenantId, ProviderId, "gpt-other", false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-missing-tenant", ProviderCatalogInspectionStatus.EntryNotFound, null, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-foreign-tenant", ProviderCatalogInspectionStatus.EntryNotFound, ForeignTenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-missing-provider", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, null, ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-wrong-provider", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, "anthropic", ModelId, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-missing-model", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, null, false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-wrong-model", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, "gpt-other", false, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("not-found-with-entry", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, ModelId, true, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData("exact-valid", ProviderCatalogInspectionStatus.Success, TenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Valid)]
    [InlineData("exact-not-found", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Missing)]
    [InlineData("not-authorized", ProviderCatalogInspectionStatus.NotAuthorized, null, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unauthorized)]
    public async Task ActivationRevalidationRequiresVerifiedCatalogProvenance(
        string scenario,
        ProviderCatalogInspectionStatus status,
        string? sourceTenantId,
        string? returnedProviderId,
        string? returnedModelId,
        bool attachEntryToNonSuccess,
        ProviderSelectionValidationStatus expectedVerdict)
    {
        _ = scenario;
        IProviderCatalogReader catalog = Substitute.For<IProviderCatalogReader>();
        IApproverPolicyResolver approvers = Substitute.For<IApproverPolicyResolver>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        AgentCommandIntent? dispatched = null;
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(intent => dispatched = intent), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr-1", MessageId: "msg-1"));

        ProviderCatalogEntryView? entry = status == ProviderCatalogInspectionStatus.Success || attachEntryToNonSuccess
            ? ValidEntry(returnedProviderId ?? ProviderId, returnedModelId ?? ModelId, capabilityVersion: 7)
            : null;
        catalog.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(status, entry)
            {
                SourceTenantId = sourceTenantId,
                SourceProviderId = returnedProviderId,
                SourceModelId = returnedModelId,
            });

        var revalidation = new AgentActivationProviderRevalidation(
            catalog, approvers, dispatcher, FixedProviderSecretReferenceObserver.Resolvable());
        var request = new AgentActivationRevalidationRequest(
            "msg-1", "corr-1", TenantId, AgentId, "admin", IsAgentsAdmin: true,
            ExpectedConfigurationVersion: 1, ProviderId, ModelId, AgentResponseMode.Automatic);

        AgentActivationRevalidationOutcome outcome = await revalidation.ExecuteAsync(request, CancellationToken.None);

        outcome.Authorized.ShouldBeTrue();
        outcome.Dispatched.ShouldBeTrue();
        outcome.ProviderVerdict.ShouldBe(expectedVerdict);
        dispatched.ShouldNotBeNull().Extensions![AgentSetupTrustedExtensions.ProviderSelectionValidation]
            .ShouldBe(expectedVerdict.ToString());
    }

    [Theory]
    [InlineData("missing-tenant", ProviderCatalogInspectionStatus.Success, null, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("foreign-tenant", ProviderCatalogInspectionStatus.Success, ForeignTenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("wrong-provider", ProviderCatalogInspectionStatus.Success, TenantId, "anthropic", ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("wrong-model", ProviderCatalogInspectionStatus.Success, TenantId, ProviderId, "gpt-other", false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-missing-tenant", ProviderCatalogInspectionStatus.EntryNotFound, null, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-foreign-tenant", ProviderCatalogInspectionStatus.EntryNotFound, ForeignTenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-missing-provider", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, null, ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-wrong-provider", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, "anthropic", ModelId, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-missing-model", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, null, false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-wrong-model", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, "gpt-other", false, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("not-found-with-entry", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, ModelId, true, ProviderSelectionValidationStatus.Unavailable, 0)]
    [InlineData("exact-valid", ProviderCatalogInspectionStatus.Success, TenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Valid, 7)]
    [InlineData("exact-not-found", ProviderCatalogInspectionStatus.EntryNotFound, TenantId, ProviderId, ModelId, false, ProviderSelectionValidationStatus.Missing, 0)]
    public async Task ProviderSelectionRequiresVerifiedProvenanceAndWithholdsForeignCapabilityVersion(
        string scenario,
        ProviderCatalogInspectionStatus status,
        string? sourceTenantId,
        string? returnedProviderId,
        string? returnedModelId,
        bool attachEntryToNonSuccess,
        ProviderSelectionValidationStatus expectedVerdict,
        int expectedCapabilityVersion)
    {
        _ = scenario;
        IProviderCatalogReader catalog = Substitute.For<IProviderCatalogReader>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        AgentCommandIntent? dispatched = null;
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(intent => dispatched = intent), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr-1", MessageId: "msg-1"));

        ProviderCatalogEntryView? entry = status == ProviderCatalogInspectionStatus.Success || attachEntryToNonSuccess
            ? ValidEntry(returnedProviderId ?? ProviderId, returnedModelId ?? ModelId, capabilityVersion: 7)
            : null;
        catalog.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(status, entry)
            {
                SourceTenantId = sourceTenantId,
                SourceProviderId = returnedProviderId,
                SourceModelId = returnedModelId,
            });

        var orchestrator = new AgentProviderSelectionOrchestrator(
            catalog, dispatcher, FixedProviderSecretReferenceObserver.Resolvable());
        var request = new AgentProviderSelectionRequest(
            "msg-1", "corr-1", TenantId, AgentId, "admin", IsAgentsAdmin: true, ProviderId, ModelId);

        AgentProviderSelectionOutcome outcome = await orchestrator.ExecuteAsync(request, CancellationToken.None);

        outcome.Authorized.ShouldBeTrue();
        outcome.Dispatched.ShouldBeTrue();
        outcome.Verdict.ShouldBe(expectedVerdict);
        outcome.CapabilityVersion.ShouldBe(expectedCapabilityVersion);
        dispatched.ShouldNotBeNull().Extensions![AgentSetupTrustedExtensions.ProviderSelectionValidation]
            .ShouldBe(expectedVerdict.ToString());
        SelectAgentProviderModel payload = JsonSerializer.Deserialize<SelectAgentProviderModel>(dispatched.Payload).ShouldNotBeNull();
        payload.ProviderCapabilityVersion.ShouldBe(expectedCapabilityVersion);
    }

    [Theory]
    [InlineData(null, ProviderId, ModelId, AgentGenerationOutcome.ProviderUnavailable)]
    [InlineData(ForeignTenantId, ProviderId, ModelId, AgentGenerationOutcome.ProviderUnavailable)]
    [InlineData(TenantId, "anthropic", ModelId, AgentGenerationOutcome.ProviderUnavailable)]
    [InlineData(TenantId, ProviderId, "gpt-other", AgentGenerationOutcome.ProviderUnavailable)]
    [InlineData(TenantId, ProviderId, ModelId, AgentGenerationOutcome.Succeeded)]
    public async Task GenerationCatalogReadRequiresVerifiedTenantAndEntryProvenance(
        string? sourceTenantId,
        string returnedProviderId,
        string returnedModelId,
        AgentGenerationOutcome expectedOutcome)
    {
        IProviderCatalogReader catalog = Substitute.For<IProviderCatalogReader>();
        catalog.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(
                ProviderCatalogInspectionStatus.Success,
                ValidEntry(returnedProviderId, returnedModelId, capabilityVersion: 2))
            {
                SourceTenantId = sourceTenantId,
            });

        GenerationCatalogRead result = await GenerationCatalogRead.ReadAsync(
            catalog, TenantId, ProviderId, ModelId, capabilityFloor: 1, CancellationToken.None);

        result.Outcome.ShouldBe(expectedOutcome);
        if (expectedOutcome == AgentGenerationOutcome.Succeeded)
        {
            result.Entry.ShouldNotBeNull();
        }
        else
        {
            result.Entry.ShouldBeNull();
        }
    }

    [Theory]
    [InlineData(" ", ModelId)]
    [InlineData(ProviderId, " ")]
    public async Task BlankSelectionIdentifiersFailClosedToUnavailableEvenOnEntryNotFound(
        string providerId,
        string modelId)
    {
        IProviderCatalogReader catalog = Substitute.For<IProviderCatalogReader>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr-1", MessageId: "msg-1"));
        catalog.GetEntryAsync(TenantId, providerId, modelId, Arg.Any<CancellationToken>())
            .Returns(new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.EntryNotFound, null)
            {
                SourceTenantId = TenantId,
                SourceProviderId = providerId,
                SourceModelId = modelId,
            });

        AgentActivationRevalidationOutcome activation = await new AgentActivationProviderRevalidation(
            catalog, Substitute.For<IApproverPolicyResolver>(), dispatcher).ExecuteAsync(
                new AgentActivationRevalidationRequest(
                    "msg-1", "corr-1", TenantId, AgentId, "admin", IsAgentsAdmin: true,
                    ExpectedConfigurationVersion: 1, providerId, modelId, AgentResponseMode.Automatic),
                CancellationToken.None);
        AgentProviderSelectionOutcome selection = await new AgentProviderSelectionOrchestrator(catalog, dispatcher)
            .ExecuteAsync(
                new AgentProviderSelectionRequest(
                    "msg-1", "corr-1", TenantId, AgentId, "admin", IsAgentsAdmin: true, providerId, modelId),
                CancellationToken.None);

        activation.ProviderVerdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);
        selection.Verdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);
        selection.CapabilityVersion.ShouldBe(0);
    }

    private static async Task<EvaluateAgentInteractionGate> RunGateAsync(ProviderCatalogEntryReadResult catalogResult)
    {
        var clock = new Story54TimeProvider();
        CurrentHumanActorEvidence actor = new(TenantId, "subject", "stable-actor", "caller", 7, 11, clock.Now, clock.Now.AddMinutes(1));
        ITenantAccessReader tenants = Substitute.For<ITenantAccessReader>();
        IConversationAccessReader conversations = Substitute.For<IConversationAccessReader>();
        IAgentInvocationReadinessReader readiness = Substitute.For<IAgentInvocationReadinessReader>();
        IAgentPartyDirectory parties = Substitute.For<IAgentPartyDirectory>();
        IProviderCatalogReader providers = Substitute.For<IProviderCatalogReader>();
        IApproverPolicyResolver approvers = Substitute.For<IApproverPolicyResolver>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();

        tenants.ReadAsync(TenantId, "subject", "caller", Arg.Any<CancellationToken>())
            .Returns(new TenantAccessReadResult(AgentInteractionGateOutcome.Satisfied, true)
            {
                CurrentActor = actor,
                Authority = new(clock, actor.ObservedAt, actor.ValidUntil),
            });
        parties.ValidateCallerPartyAsync(TenantId, "caller", Arg.Any<CurrentHumanActorEvidence>(), Arg.Any<CancellationToken>())
            .Returns(new AgentPartyValidationResult(PartyLinkValidationStatus.Valid, "caller") { CallerValidUntil = actor.ValidUntil });
        parties.ValidateExistingPartyAsync(TenantId, "agent-party", Arg.Any<CancellationToken>())
            .Returns(new AgentPartyValidationResult(PartyLinkValidationStatus.Valid, "agent-party"));
        conversations.ReadAsync(TenantId, "conversation", "caller", Arg.Any<CancellationToken>())
            .Returns(new ConversationAccessReadResult(AgentInteractionGateOutcome.Satisfied, true)
            {
                SourceTenantId = TenantId,
                SourceConversationId = "conversation",
                AuthorizedPartyId = "caller",
            });
        readiness.ReadAsync(TenantId, AgentId, Arg.Any<CancellationToken>())
            .Returns(new AgentInvocationReadiness(true, AgentLifecycleStatus.Active, true, "agent-party",
                AgentResponseMode.Automatic, true, ProviderId, ModelId, null, true, true)
            {
                SourceTenantId = TenantId,
                SourceAgentId = AgentId,
            });
        providers.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(catalogResult);

        AgentCommandIntent? dispatched = null;
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(intent => dispatched = intent), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr-1", MessageId: "msg-1"));

        var orchestrator = new AgentInteractionGateOrchestrator(
            tenants, conversations, readiness, parties, providers, approvers, dispatcher, clock);
        var request = new AgentInteractionGateRequest(
            "msg-1", "corr-1", TenantId, "interaction-1", AgentId, "subject", "caller", "conversation",
            ProviderId, ModelId, AgentResponseMode.Automatic, null, null);

        await orchestrator.ExecuteAsync(request, CancellationToken.None);

        dispatched.ShouldNotBeNull();
        return JsonSerializer.Deserialize<EvaluateAgentInteractionGate>(dispatched.Payload).ShouldNotBeNull();
    }

    /// <summary>Empty tenant scope is only valid on an unprojected zero-sequence model for a non-blank tenant.</summary>
    [Theory]
    [InlineData("tenant-a", "", 0L, true)]
    [InlineData("tenant-a", "", 1L, false)]
    [InlineData("tenant-a", "", -1L, false)]
    [InlineData("tenant-a", "tenant-a", 1L, true)]
    [InlineData("tenant-a", "tenant-a", -1L, false)]
    [InlineData("tenant-a", "tenant-b", 0L, false)]
    [InlineData("", "", 1L, false)]
    [InlineData(" ", "", 0L, false)]
    public void TenantEnablementReadModelIsScopedToRequiresZeroSequenceWhenTenantIdIsEmpty(
        string requestedTenantId,
        string modelTenantId,
        long lastSequenceNumber,
        bool expected)
    {
        var model = new TenantProviderEnablementReadModel
        {
            LastSequenceNumber = lastSequenceNumber,
            State = new TenantProviderEnablementState { TenantId = modelTenantId },
        };

        model.IsScopedTo(requestedTenantId).ShouldBe(expected);
    }

    /// <summary>Corrupt null fields, negative sequences, foreign metadata, or populated unscoped state always fail closed.</summary>
    [Theory]
    [InlineData("null-state")]
    [InlineData("null-entries")]
    [InlineData("null-command-ids")]
    [InlineData("matched-null-entries")]
    [InlineData("matched-null-command-ids")]
    [InlineData("nonzero-revision")]
    [InlineData("has-command-id")]
    [InlineData("has-entry")]
    [InlineData("has-projection-version")]
    [InlineData("has-projected-at")]
    public void TenantEnablementReadModelIsScopedToFailsClosedOnCorruptOrPopulatedModels(string scenario)
    {
        TenantProviderEnablementReadModel model = scenario switch
        {
            "null-state" => new TenantProviderEnablementReadModel { State = null! },
            "null-entries" => new TenantProviderEnablementReadModel { State = new TenantProviderEnablementState { Entries = null! } },
            "null-command-ids" => new TenantProviderEnablementReadModel { ProjectedCommandMessageIds = null! },
            "matched-null-entries" => new TenantProviderEnablementReadModel
            {
                LastSequenceNumber = 1,
                State = new TenantProviderEnablementState { TenantId = TenantId, Entries = null! },
            },
            "matched-null-command-ids" => new TenantProviderEnablementReadModel
            {
                LastSequenceNumber = 1,
                State = new TenantProviderEnablementState { TenantId = TenantId },
                ProjectedCommandMessageIds = null!,
            },
            "nonzero-revision" => new TenantProviderEnablementReadModel { State = new TenantProviderEnablementState { Revision = 1 } },
            "has-command-id" => new TenantProviderEnablementReadModel { ProjectedCommandMessageIds = ["msg-1"] },
            "has-entry" => new TenantProviderEnablementReadModel
            {
                State = new TenantProviderEnablementState
                {
                    Entries = { ["openai:gpt-4o"] = new TenantProviderEntryState { Enabled = true } },
                },
            },
            "has-projection-version" => new TenantProviderEnablementReadModel { ProjectionVersion = "foreign-v1" },
            "has-projected-at" => new TenantProviderEnablementReadModel
            {
                ProjectedAt = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        model.IsScopedTo(TenantId).ShouldBeFalse();
    }

    /// <summary>An unscoped empty tenant model with a non-zero sequence fails closed instead of suppressing entries as EntryNotFound.</summary>
    [Theory]
    [InlineData(1L)]
    [InlineData(-1L)]
    public async Task ProjectedProviderCatalogReaderRejectsUnscopedEmptyTenantModelWithNonZeroSequence(long lastSequenceNumber)
    {
        var store = new FakeReadModelStore();
        store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId), new ProviderCatalogReadModel
        {
            CatalogId = ProviderCatalogIdentity.PlatformTenantId,
            TenantId = ProviderCatalogIdentity.PlatformTenantId,
            Entries = [ValidEntry()],
            StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal)
            {
                [ProviderCatalogIdentity.EntryId(ProviderId, ModelId)] = 1,
            },
        });
        store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), new TenantProviderEnablementReadModel
        {
            LastSequenceNumber = lastSequenceNumber,
        });

        IAgentAdministrationContextProvider context = Substitute.For<IAgentAdministrationContextProvider>();
        context.GetContextAsync(false, Arg.Any<CancellationToken>())
            .Returns(new AgentAdministrationContext(TenantId, "admin", IsAgentsAdmin: true));
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(0, null, null, lastSequenceNumber, 0, false, null));
            });

        var reader = new ProjectedProviderCatalogReader(
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            context,
            gateway);

        ProviderCatalogEntryReadResult result = await reader.GetEntryAsync(TenantId, ProviderId, ModelId, CancellationToken.None);

        result.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        result.Entry.ShouldBeNull();
        result.SourceTenantId.ShouldBeNull();
        result.SourceProviderId.ShouldBeNull();
        result.SourceModelId.ShouldBeNull();
        gateway.ReceivedCalls().ShouldBeEmpty();
    }

    private static ProviderCatalogEntryView ValidEntry(
        string providerId = ProviderId,
        string modelId = ModelId,
        bool selectable = true,
        int capabilityVersion = 1,
        ProviderDataHandlingRecord? terms = null)
        => new(
            providerId,
            modelId,
            "OpenAI GPT-4o",
            ProviderModelStatus.Enabled,
            SupportsTextGeneration: true,
            ContextWindowTokenLimit: 128_000,
            MaxOutputTokenLimit: 16_000,
            new ProviderModelTimeoutPolicy(30_000, 2),
            ProviderModelCapabilityFlags.Streaming,
            ProviderConfigurationState.Configured,
            "cfg-ref-1",
            selectable,
            capabilityVersion,
            new ProviderModelPricing("USD", 0.002m, 0.008m, 1),
            terms);
}
