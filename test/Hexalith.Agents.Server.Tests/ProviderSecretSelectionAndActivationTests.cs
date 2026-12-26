using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Agent;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.Agent.Events;
using Hexalith.Agents.Contracts.Agent.Events.Rejections;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;

using NSubstitute;

using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Story 5.25 (R5, R8, R18): verifies the full secret re-observation matrix across both
/// <see cref="AgentProviderSelectionOrchestrator"/> and <see cref="AgentActivationProviderRevalidation"/>, including
/// cross-seam proof against <see cref="AgentAggregate"/> that rejected selection/activation never mutates the
/// recorded model or activates the Agent.
/// </summary>
public sealed class ProviderSecretSelectionAndActivationTests
{
    private const string TenantId = "acme";
    private const string AgentId = "hexa";
    private const string ProviderId = "openai";
    private const string ModelId = "gpt-4o";
    private static readonly DateTimeOffset ObservedAt = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ProviderSecretObservationOutcome.Missing, ProviderSelectionValidationStatus.NotConfigured)]
    [InlineData(ProviderSecretObservationOutcome.Denied, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData(ProviderSecretObservationOutcome.Unresolved, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData(ProviderSecretObservationOutcome.Unavailable, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData(ProviderSecretObservationOutcome.Unknown, ProviderSelectionValidationStatus.Unavailable)]
    [InlineData(ProviderSecretObservationOutcome.Resolvable, ProviderSelectionValidationStatus.Valid)]
    public async Task Selection_and_activation_map_current_secret_observation_and_enforce_aggregate_state_safety(
        ProviderSecretObservationOutcome observationOutcome,
        ProviderSelectionValidationStatus expectedVerdict)
    {
        IProviderCatalogReader reader = Substitute.For<IProviderCatalogReader>();
        reader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(SuccessRead(EligibleConfiguredEntry()));
        var observer = FixedProviderSecretReferenceObserver.WithOutcome(observationOutcome, ObservedAt);
        var dispatched = new List<AgentCommandIntent>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(dispatched.Add), Arg.Any<CancellationToken>())
            .Returns(call => new SubmitCommandResponse(call.Arg<AgentCommandIntent>().CorrelationId, null, call.Arg<AgentCommandIntent>().MessageId));

        var selectionOrchestrator = new AgentProviderSelectionOrchestrator(reader, dispatcher, observer);
        AgentProviderSelectionOutcome selectionOutcome = await selectionOrchestrator.ExecuteAsync(
            new AgentProviderSelectionRequest(
                "msg-select", "corr-1", TenantId, AgentId, "admin-user", IsAgentsAdmin: true, ProviderId, ModelId,
                new Dictionary<string, string>
                {
                    [AgentSetupTrustedExtensions.ProviderSelectionValidation] = "Valid",
                    [AgentSetupTrustedExtensions.ProviderConfigurationObservation] = "Resolvable",
                }),
            CancellationToken.None);

        selectionOutcome.Authorized.ShouldBeTrue();
        selectionOutcome.Dispatched.ShouldBeTrue();
        selectionOutcome.Verdict.ShouldBe(expectedVerdict);
        observer.CallCount.ShouldBe(1);

        // Cross-seam verification against the real AgentAggregate for selection.
        AgentState selectionState = CreatedDraftAgent(existingProviderId: "anthropic", existingModelId: "claude-old");
        AgentCommandIntent selectionIntent = dispatched[0];
        SelectAgentProviderModel selectCommand = JsonSerializer.Deserialize<SelectAgentProviderModel>(selectionIntent.Payload).ShouldNotBeNull();
        DomainResult selectAggregateResult = AgentAggregate.Handle(selectCommand, selectionState, ToEnvelope(selectionIntent));
        if (expectedVerdict == ProviderSelectionValidationStatus.Valid)
        {
            selectAggregateResult.IsSuccess.ShouldBeTrue();
            AgentProviderModelSelected selectedEvent = selectAggregateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<AgentProviderModelSelected>();
            selectionState.Apply(selectedEvent);
            selectionState.ProviderId.ShouldBe(ProviderId);
            selectionState.ModelId.ShouldBe(ModelId);
        }
        else
        {
            selectAggregateResult.IsRejection.ShouldBeTrue();
            AgentProviderModelSelectionRejected rejected = selectAggregateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<AgentProviderModelSelectionRejected>();
            rejected.Status.ShouldBe(expectedVerdict);
            selectionState.ProviderId.ShouldBe("anthropic");
            selectionState.ModelId.ShouldBe("claude-old");
        }

        // Now exercise activation revalidation on the same previously configured entry.
        var activationOrchestrator = new AgentActivationProviderRevalidation(
            reader, Substitute.For<IApproverPolicyResolver>(), dispatcher, observer);
        AgentActivationRevalidationOutcome activationOutcome = await activationOrchestrator.ExecuteAsync(
            new AgentActivationRevalidationRequest(
                "msg-activate", "corr-2", TenantId, AgentId, "admin-user", IsAgentsAdmin: true,
                ExpectedConfigurationVersion: 4, SelectedProviderId: ProviderId, SelectedModelId: ModelId,
                ResponseMode: AgentResponseMode.Automatic),
            CancellationToken.None);

        activationOutcome.Authorized.ShouldBeTrue();
        activationOutcome.Dispatched.ShouldBeTrue();
        activationOutcome.ProviderVerdict.ShouldBe(expectedVerdict);
        observer.CallCount.ShouldBe(2);

        // Cross-seam verification against the real AgentAggregate for activation.
        AgentState activationState = ReadyToActivateDraftAgent();
        AgentCommandIntent activationIntent = dispatched[1];
        DomainResult activateResult = AgentAggregate.Handle(new ActivateAgent(), activationState, ToEnvelope(activationIntent));
        if (expectedVerdict == ProviderSelectionValidationStatus.Valid)
        {
            activateResult.IsSuccess.ShouldBeTrue();
            activateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<AgentActivated>();
        }
        else
        {
            activateResult.IsRejection.ShouldBeTrue();
            AgentActivationBlockedRejection blocked = activateResult.Events.ShouldHaveSingleItem().ShouldBeOfType<AgentActivationBlockedRejection>();
            blocked.Blockers.ShouldContain(AgentActivationBlocker.ProviderUnavailable);
            activationState.Lifecycle.ShouldBe(AgentLifecycleStatus.Draft);
        }
    }

    [Theory]
    [InlineData("absent", ProviderSelectionValidationStatus.Missing)]
    [InlineData("disabled", ProviderSelectionValidationStatus.Disabled)]
    [InlineData("non-text-gen", ProviderSelectionValidationStatus.NotTextGenerationCapable)]
    [InlineData("not-configured", ProviderSelectionValidationStatus.NotConfigured)]
    [InlineData("blank-handle", ProviderSelectionValidationStatus.NotConfigured)]
    [InlineData("zero-input-price", ProviderSelectionValidationStatus.Unpriced)]
    [InlineData("zero-output-price", ProviderSelectionValidationStatus.Unpriced)]
    public async Task Precedence_gates_reject_without_probing_secret_observer_for_both_selection_and_activation(
        string scenario,
        ProviderSelectionValidationStatus expectedVerdict)
    {
        IProviderCatalogReader reader = Substitute.For<IProviderCatalogReader>();
        ProviderCatalogEntryReadResult readResult = scenario switch
        {
            "absent" => new ProviderCatalogEntryReadResult(ProviderCatalogInspectionStatus.EntryNotFound, null)
            {
                SourceTenantId = TenantId,
                SourceProviderId = ProviderId,
                SourceModelId = ModelId,
            },
            "disabled" => SuccessRead(EligibleConfiguredEntry() with { Status = ProviderModelStatus.Disabled }),
            "non-text-gen" => SuccessRead(EligibleConfiguredEntry() with { SupportsTextGeneration = false }),
            "not-configured" => SuccessRead(EligibleConfiguredEntry() with { ConfigurationState = ProviderConfigurationState.NotConfigured }),
            "blank-handle" => SuccessRead(EligibleConfiguredEntry() with { ConfigurationReferenceId = "   " }),
            "zero-input-price" => SuccessRead(EligibleConfiguredEntry() with
            {
                Pricing = EligibleConfiguredEntry().Pricing! with { InputTokenUnitPrice = 0m },
            }),
            "zero-output-price" => SuccessRead(EligibleConfiguredEntry() with
            {
                Pricing = EligibleConfiguredEntry().Pricing! with { OutputTokenUnitPrice = 0m },
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };
        reader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>()).Returns(readResult);

        IProviderSecretReferenceObserver observer = Substitute.For<IProviderSecretReferenceObserver>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr", null, "msg"));

        AgentProviderSelectionOutcome selection = await new AgentProviderSelectionOrchestrator(reader, dispatcher, observer)
            .ExecuteAsync(new AgentProviderSelectionRequest("msg-1", "corr-1", TenantId, AgentId, "admin", true, ProviderId, ModelId), CancellationToken.None);
        AgentActivationRevalidationOutcome activation = await new AgentActivationProviderRevalidation(
                reader, Substitute.For<IApproverPolicyResolver>(), dispatcher, observer)
            .ExecuteAsync(new AgentActivationRevalidationRequest(
                "msg-2", "corr-2", TenantId, AgentId, "admin", true, 4, ProviderId, ModelId, AgentResponseMode.Automatic), CancellationToken.None);

        selection.Verdict.ShouldBe(expectedVerdict);
        activation.ProviderVerdict.ShouldBe(expectedVerdict);
        await observer.DidNotReceiveWithAnyArgs().ObserveAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Null_observation_maps_to_not_configured_while_default_timestamp_throwing_or_omitted_observer_maps_to_unavailable()
    {
        IProviderCatalogReader reader = Substitute.For<IProviderCatalogReader>();
        reader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(SuccessRead(EligibleConfiguredEntry()));
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr", null, "msg"));

        IProviderSecretReferenceObserver nullObserver = Substitute.For<IProviderSecretReferenceObserver>();
        nullObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ProviderSecretReferenceObservation>(null!));

        IProviderSecretReferenceObserver defaultTimestampObserver = Substitute.For<IProviderSecretReferenceObserver>();
        defaultTimestampObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderSecretReferenceObservation(ProviderSecretObservationOutcome.Resolvable, default));

        IProviderSecretReferenceObserver missingDefaultTimestampObserver = Substitute.For<IProviderSecretReferenceObserver>();
        missingDefaultTimestampObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ProviderSecretReferenceObservation.Missing(default));

        IProviderSecretReferenceObserver throwingObserver = Substitute.For<IProviderSecretReferenceObserver>();
        throwingObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ProviderSecretReferenceObservation>>(_ => throw new InvalidOperationException("secret-store-error"));

        (await new AgentProviderSelectionOrchestrator(reader, dispatcher, nullObserver)
            .ExecuteAsync(new("msg-1", "corr-1", TenantId, AgentId, "admin", true, ProviderId, ModelId), CancellationToken.None))
            .Verdict.ShouldBe(ProviderSelectionValidationStatus.NotConfigured);

        (await new AgentProviderSelectionOrchestrator(reader, dispatcher, defaultTimestampObserver)
            .ExecuteAsync(new("msg-2", "corr-2", TenantId, AgentId, "admin", true, ProviderId, ModelId), CancellationToken.None))
            .Verdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);

        (await new AgentProviderSelectionOrchestrator(reader, dispatcher, missingDefaultTimestampObserver)
            .ExecuteAsync(new("msg-2b", "corr-2b", TenantId, AgentId, "admin", true, ProviderId, ModelId), CancellationToken.None))
            .Verdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);

        (await new AgentProviderSelectionOrchestrator(reader, dispatcher, throwingObserver)
            .ExecuteAsync(new("msg-3", "corr-3", TenantId, AgentId, "admin", true, ProviderId, ModelId), CancellationToken.None))
            .Verdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);

        // Omitted observer uses fail-closed UnavailableProviderSecretReferenceObserver.
        (await new AgentProviderSelectionOrchestrator(reader, dispatcher)
            .ExecuteAsync(new("msg-4", "corr-4", TenantId, AgentId, "admin", true, ProviderId, ModelId), CancellationToken.None))
            .Verdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);
        (await new AgentActivationProviderRevalidation(reader, Substitute.For<IApproverPolicyResolver>(), dispatcher)
            .ExecuteAsync(new("msg-5", "corr-5", TenantId, AgentId, "admin", true, 4, ProviderId, ModelId, AgentResponseMode.Automatic), CancellationToken.None))
            .ProviderVerdict.ShouldBe(ProviderSelectionValidationStatus.Unavailable);
    }

    [Fact]
    public async Task Activation_denies_when_authority_expires_across_secret_observation_and_propagates_cancellation()
    {
        var clock = new Story54TimeProvider { Now = ObservedAt };
        var authority = new AgentAuthorityValidity(clock, clock.Now, clock.Now.AddSeconds(5));
        IProviderCatalogReader reader = Substitute.For<IProviderCatalogReader>();
        reader.GetEntryAsync(TenantId, ProviderId, ModelId, Arg.Any<CancellationToken>())
            .Returns(SuccessRead(EligibleConfiguredEntry()));
        IProviderSecretReferenceObserver observer = Substitute.For<IProviderSecretReferenceObserver>();
        observer.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                clock.Now = clock.Now.AddSeconds(10);
                return Task.FromResult(ProviderSecretReferenceObservation.Resolvable(clock.Now));
            });
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();

        var activation = new AgentActivationProviderRevalidation(
            reader, Substitute.For<IApproverPolicyResolver>(), dispatcher, observer);
        AgentActivationRevalidationOutcome outcome = await activation.ExecuteAsync(
            new AgentActivationRevalidationRequest(
                "msg-1", "corr-1", TenantId, AgentId, "admin", true, 4, ProviderId, ModelId, AgentResponseMode.Automatic)
            { Authority = authority },
            CancellationToken.None);

        outcome.Authorized.ShouldBeFalse();
        outcome.Dispatched.ShouldBeFalse();
        await dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);

        using var cts = new CancellationTokenSource();
        IProviderSecretReferenceObserver cancellingObserver = Substitute.For<IProviderSecretReferenceObserver>();
        cancellingObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return Task.FromException<ProviderSecretReferenceObservation>(new OperationCanceledException(cts.Token));
            });
        await Should.ThrowAsync<OperationCanceledException>(() =>
            new AgentActivationProviderRevalidation(reader, Substitute.For<IApproverPolicyResolver>(), dispatcher, cancellingObserver)
                .ExecuteAsync(new AgentActivationRevalidationRequest(
                    "msg-2", "corr-2", TenantId, AgentId, "admin", true, 4, ProviderId, ModelId, AgentResponseMode.Automatic), cts.Token));
    }

    private static ProviderCatalogEntryReadResult SuccessRead(ProviderCatalogEntryView entry)
        => new(ProviderCatalogInspectionStatus.Success, entry)
        {
            SourceTenantId = TenantId,
            SourceProviderId = ProviderId,
            SourceModelId = ModelId,
        };

    private static ProviderCatalogEntryView EligibleConfiguredEntry()
        => new(
            ProviderId,
            ModelId,
            "OpenAI GPT-4o",
            ProviderModelStatus.Enabled,
            SupportsTextGeneration: true,
            128_000,
            16_000,
            new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.Streaming,
            ProviderConfigurationState.Configured,
            "cfg-openai-gpt4o",
            IsSelectableForNewActiveUse: true,
            CapabilityVersion: 3,
            new ProviderModelPricing("USD", 0.002m, 0.008m, 1),
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1, ObservedAt));

    private static AgentState CreatedDraftAgent(string existingProviderId, string existingModelId)
    {
        var state = new AgentState();
        state.Apply(new AgentCreated(AgentId, TenantId, "hexa", null, "Safe operating instructions.", 1, 1));
        state.Apply(new AgentProviderModelSelected(AgentId, existingProviderId, existingModelId, 1, 2));
        return state;
    }

    private static AgentState ReadyToActivateDraftAgent()
    {
        var state = new AgentState();
        state.Apply(new AgentCreated(AgentId, TenantId, "hexa", null, "Safe operating instructions.", 1, 1));
        state.Apply(new AgentPartyIdentityLinked(AgentId, "party-hexa", 2));
        state.Apply(new AgentProviderModelSelected(AgentId, ProviderId, ModelId, 3, 3));
        state.Apply(new AgentResponseModeConfigured(AgentId, AgentResponseMode.Automatic, 4));
        state.Apply(new AgentContentSafetyPolicyConfigured(
            AgentId,
            new AgentContentSafetyConfiguration(
                new AgentContentSafetyPolicy(
                    ["no-unsafe"],
                    ["violence"],
                    [],
                    ContentSafetyFailureHandling.BlockAndAudit,
                    ContentSafetyAuditTreatment.MetadataOnly),
                AutomaticModePolicy: null,
                ConfirmationModePolicy: null),
            1,
            4));
        return state;
    }

    private static CommandEnvelope ToEnvelope(AgentCommandIntent intent)
        => new(
            intent.MessageId,
            intent.TenantId,
            intent.Domain,
            intent.AggregateId,
            intent.CommandType,
            intent.Payload,
            intent.CorrelationId,
            intent.CausationId,
            intent.UserId,
            intent.Extensions);
}
