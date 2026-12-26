using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Client;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Composition;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Story 5.25 (R4, R9, R10): verifies server-side secret-reference observation in
/// <see cref="ProviderCatalogAdministrationOrchestrator"/>, fail-closed default observer composition
/// (<see cref="UnavailableProviderSecretReferenceObserver"/>), cross-seam agreement with
/// <see cref="ProviderCatalogAggregate"/>, ingress reserved-extension stripping, and scoped command-status gating.
/// </summary>
public sealed class ProviderSecretObservationOrchestratorTests
{
    private const string MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string CorrelationId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
    private const string Handle = "cfg-openai-gpt4o";
    private static readonly DateTimeOffset ObservedAt = new(2026, 12, 26, 12, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Default_observer_returns_unavailable_without_external_seams_and_is_composed_by_default()
    {
        var clock = new Story54TimeProvider { Now = ObservedAt };
        var observer = new UnavailableProviderSecretReferenceObserver(clock);

        ProviderSecretReferenceObservation observation = await observer.ObserveAsync(
            "openai", "gpt-4o", Handle, CancellationToken.None);

        observation.Outcome.ShouldBe(ProviderSecretObservationOutcome.Unavailable);
        observation.ObservedAt.ShouldBe(ObservedAt);
        observation.IsResolvable.ShouldBeFalse();

        ServiceCollection defaultServices = new();
        defaultServices.AddSingleton<IAgentCommandDispatcher, DeferredAgentCommandDispatcher>();
        defaultServices.AddSingleton(AgentsClient.Unavailable());
        defaultServices.AddSingleton(Substitute.For<IReadModelStore>());
        IConfiguration configuration = new ConfigurationBuilder().Build();
        _ = defaultServices.AddAgentSetupServices(configuration);
        using ServiceProvider defaultProvider = defaultServices.BuildServiceProvider();

        defaultProvider.GetRequiredService<IProviderSecretReferenceObserver>()
            .ShouldBeOfType<UnavailableProviderSecretReferenceObserver>();
        defaultProvider.GetRequiredService<IDomainServiceAdministratorVerifier>()
            .ShouldBeOfType<AgentsDomainServiceAdministratorVerifier>();

        // Pre-registered host implementation is preserved.
        FixedProviderSecretReferenceObserver hostObserver = FixedProviderSecretReferenceObserver.Resolvable(ObservedAt);
        ServiceCollection hostServices = new();
        hostServices.AddSingleton<IProviderSecretReferenceObserver>(hostObserver);
        hostServices.AddSingleton<IAgentCommandDispatcher, DeferredAgentCommandDispatcher>();
        hostServices.AddSingleton(AgentsClient.Unavailable());
        hostServices.AddSingleton(Substitute.For<IReadModelStore>());
        _ = hostServices.AddAgentSetupServices(configuration);
        using ServiceProvider hostProvider = hostServices.BuildServiceProvider();

        hostProvider.GetRequiredService<IProviderSecretReferenceObserver>().ShouldBeSameAs(hostObserver);
    }

    [Theory]
    [InlineData(ProviderSecretObservationOutcome.Resolvable, ProviderConfigurationState.Configured, "Resolvable")]
    [InlineData(ProviderSecretObservationOutcome.Missing, ProviderConfigurationState.NotConfigured, "Missing")]
    [InlineData(ProviderSecretObservationOutcome.Denied, ProviderConfigurationState.NotConfigured, "Denied")]
    [InlineData(ProviderSecretObservationOutcome.Unresolved, ProviderConfigurationState.NotConfigured, "Unresolved")]
    [InlineData(ProviderSecretObservationOutcome.Unavailable, ProviderConfigurationState.NotConfigured, "Unavailable")]
    [InlineData(ProviderSecretObservationOutcome.Unknown, ProviderConfigurationState.NotConfigured, "Unavailable")]
    public async Task Create_and_update_attach_trusted_observation_and_agree_with_pure_catalog_aggregate(
        ProviderSecretObservationOutcome outcome,
        ProviderConfigurationState expectedState,
        string expectedExtensionOutcome)
    {
        var clock = new Story54TimeProvider { Now = ObservedAt };
        var observer = FixedProviderSecretReferenceObserver.WithOutcome(outcome, ObservedAt);
        List<AgentCommandIntent> dispatched = [];
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(dispatched.Add), Arg.Any<CancellationToken>())
            .Returns(call => new SubmitCommandResponse(call.Arg<AgentCommandIntent>().CorrelationId, null, call.Arg<AgentCommandIntent>().MessageId));

        var orchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, observer, clock);
        CreateProviderModelEntry create = CreateCommand(Handle);
        AgentAdministrationOutcome createOutcome = await orchestrator.CreateAsync(Request(), create, CancellationToken.None);

        createOutcome.Authorized.ShouldBeTrue();
        createOutcome.Dispatched.ShouldBeTrue();
        observer.CallCount.ShouldBe(1);
        AgentCommandIntent createIntent = dispatched.ShouldHaveSingleItem();
        createIntent.Extensions.ShouldNotBeNull();
        createIntent.Extensions[ProviderCatalogAggregate.ConfigurationObservationExtensionKey].ShouldBe(expectedExtensionOutcome);
        createIntent.Extensions[ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey]
            .ShouldBe(AgentSetupTrustedExtensions.FormatCanonicalObservedAt(ObservedAt));

        // Cross-seam verification against the pure ProviderCatalogAggregate.
        DomainResult createdResult = ProviderCatalogAggregate.Handle(create, state: null, ToEnvelope(createIntent));
        createdResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryCreated created = createdResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>();
        created.ConfigurationState.ShouldBe(expectedState);
        created.ConfigurationReferenceId.ShouldBe(Handle);

        var catalogState = new ProviderCatalogState();
        catalogState.Apply(created);

        UpdateProviderModelEntry update = UpdateCommand(Handle, "OpenAI GPT-4o Updated");
        AgentAdministrationOutcome updateOutcome = await orchestrator.UpdateAsync(Request(), update, CancellationToken.None);

        updateOutcome.Authorized.ShouldBeTrue();
        updateOutcome.Dispatched.ShouldBeTrue();
        observer.CallCount.ShouldBe(2);
        AgentCommandIntent updateIntent = dispatched[1];
        updateIntent.Extensions.ShouldNotBeNull();
        updateIntent.Extensions[ProviderCatalogAggregate.ConfigurationObservationExtensionKey].ShouldBe(expectedExtensionOutcome);

        DomainResult updatedResult = ProviderCatalogAggregate.Handle(update, catalogState, ToEnvelope(updateIntent));
        updatedResult.IsSuccess.ShouldBeTrue();
        ProviderModelEntryMetadataUpdated updated = updatedResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryMetadataUpdated>();
        updated.ConfigurationState.ShouldBe(expectedState);
    }

    [Fact]
    public async Task Create_with_missing_timestamp_or_throwing_observer_fails_closed_to_not_configured()
    {
        var clock = new Story54TimeProvider { Now = ObservedAt };
        IProviderSecretReferenceObserver badTimestampObserver = Substitute.For<IProviderSecretReferenceObserver>();
        badTimestampObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderSecretReferenceObservation(ProviderSecretObservationOutcome.Resolvable, default));
        IProviderSecretReferenceObserver throwingObserver = Substitute.For<IProviderSecretReferenceObserver>();
        throwingObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ProviderSecretReferenceObservation>>(_ => throw new InvalidOperationException("vault-down"));

        foreach (IProviderSecretReferenceObserver observer in new[] { badTimestampObserver, throwingObserver })
        {
            AgentCommandIntent? captured = null;
            IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
            dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(i => captured = i), Arg.Any<CancellationToken>())
                .Returns(new SubmitCommandResponse(CorrelationId, null, MessageId));

            var orchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, observer, clock);
            CreateProviderModelEntry command = CreateCommand(Handle);

            AgentAdministrationOutcome outcome = await orchestrator.CreateAsync(Request(), command, CancellationToken.None);

            outcome.Dispatched.ShouldBeTrue();
            captured.ShouldNotBeNull();
            captured.Extensions![ProviderCatalogAggregate.ConfigurationObservationExtensionKey].ShouldBe("Unavailable");
            DomainResult result = ProviderCatalogAggregate.Handle(command, null, ToEnvelope(captured));
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>()
                .ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("cfg-openai\n")]
    [InlineData("https://vault.example/secrets/openai")]
    public async Task Create_without_safe_handle_does_not_probe_observer_and_strips_forged_client_extensions(string? handle)
    {
        IProviderSecretReferenceObserver observer = Substitute.For<IProviderSecretReferenceObserver>();
        AgentCommandIntent? captured = null;
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(i => captured = i), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse(CorrelationId, null, MessageId));

        var forgedExtensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ProviderCatalogAggregate.ConfigurationObservationExtensionKey] = "Resolvable",
            [ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey] = AgentSetupTrustedExtensions.FormatCanonicalObservedAt(ObservedAt),
            ["PROVIDER:CONFIGURATIONOBSERVATION"] = "Resolvable",
            ["actor:agentsProviderAdmin"] = "true",
            ["trace-note"] = "benign",
        };
        var orchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, observer);

        AgentAdministrationOutcome outcome = await orchestrator.CreateAsync(
            Request(forgedExtensions),
            CreateCommand(handle),
            CancellationToken.None);

        outcome.Dispatched.ShouldBeTrue();
        await observer.DidNotReceiveWithAnyArgs().ObserveAsync(default!, default!, default!, default);
        captured.ShouldNotBeNull();
        captured.Extensions.ShouldNotBeNull();
        captured.Extensions.ContainsKey(ProviderCatalogAggregate.ConfigurationObservationExtensionKey).ShouldBeFalse();
        captured.Extensions.ContainsKey(ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey).ShouldBeFalse();
        captured.Extensions.ContainsKey("PROVIDER:CONFIGURATIONOBSERVATION").ShouldBeFalse();
        captured.Extensions["trace-note"].ShouldBe("benign");

        if (string.IsNullOrWhiteSpace(handle))
        {
            DomainResult result = ProviderCatalogAggregate.Handle(CreateCommand(handle), null, ToEnvelope(captured));
            result.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>()
                .ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
        }
    }

    [Fact]
    public async Task Forged_resolvable_extension_is_replaced_by_real_negative_observation()
    {
        var observer = FixedProviderSecretReferenceObserver.WithOutcome(ProviderSecretObservationOutcome.Denied, ObservedAt);
        AgentCommandIntent? captured = null;
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Do<AgentCommandIntent>(i => captured = i), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse(CorrelationId, null, MessageId));

        var forgedExtensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ProviderCatalogAggregate.ConfigurationObservationExtensionKey] = "Resolvable",
            [ProviderCatalogAggregate.ConfigurationObservedAtExtensionKey] = AgentSetupTrustedExtensions.FormatCanonicalObservedAt(ObservedAt),
        };
        var orchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, observer);

        await orchestrator.CreateAsync(Request(forgedExtensions), CreateCommand(Handle), CancellationToken.None);

        captured.ShouldNotBeNull();
        captured.Extensions![ProviderCatalogAggregate.ConfigurationObservationExtensionKey].ShouldBe("Denied");
        ProviderCatalogAggregate.Handle(CreateCommand(Handle), null, ToEnvelope(captured))
            .Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>()
            .ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);
    }

    [Fact]
    public async Task Authority_expiry_across_secret_observation_denies_before_dispatch_and_cancellation_propagates()
    {
        var clock = new Story54TimeProvider { Now = ObservedAt };
        var authority = new AgentAuthorityValidity(clock, clock.Now, clock.Now.AddSeconds(5));
        IProviderSecretReferenceObserver expiringObserver = Substitute.For<IProviderSecretReferenceObserver>();
        expiringObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                clock.Now = clock.Now.AddSeconds(10);
                return Task.FromResult(ProviderSecretReferenceObservation.Resolvable(clock.Now));
            });
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        var orchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, expiringObserver, clock);

        AgentAdministrationOutcome denied = await orchestrator.CreateAsync(
            Request() with { Authority = authority },
            CreateCommand(Handle),
            CancellationToken.None);

        denied.Authorized.ShouldBeFalse();
        denied.Dispatched.ShouldBeFalse();
        await dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);

        using var cts = new CancellationTokenSource();
        IProviderSecretReferenceObserver cancellingObserver = Substitute.For<IProviderSecretReferenceObserver>();
        cancellingObserver.ObserveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return Task.FromException<ProviderSecretReferenceObservation>(new OperationCanceledException(cts.Token));
            });
        var cancellingOrchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, cancellingObserver, clock);

        await Should.ThrowAsync<OperationCanceledException>(() =>
            cancellingOrchestrator.CreateAsync(Request(), CreateCommand(Handle), cts.Token));
    }

    [Theory]
    [InlineData("", "gpt-4o")]
    [InlineData("   ", "gpt-4o")]
    [InlineData("openai", "")]
    [InlineData("openai", "   ")]
    public async Task Blank_provider_or_model_identity_fails_before_probing_secret_observer(string providerId, string modelId)
    {
        IProviderSecretReferenceObserver observer = Substitute.For<IProviderSecretReferenceObserver>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        var orchestrator = new ProviderCatalogAdministrationOrchestrator(dispatcher, observer);
        CreateProviderModelEntry invalid = CreateCommand(Handle) with { ProviderId = providerId, ModelId = modelId };

        await Should.ThrowAsync<ArgumentException>(() =>
            orchestrator.CreateAsync(Request(), invalid, CancellationToken.None));

        await observer.DidNotReceiveWithAnyArgs().ObserveAsync(default!, default!, default!, default);
        await dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);
    }

    [Fact]
    public async Task Platform_catalog_operations_refuse_writes_when_status_reader_does_not_support_system_scope()
    {
        IAgentAdministrationContextProvider contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
        var admin = new AgentAdministrationContext("tenant-a", "operator", IsAgentsAdmin: false, IsPlatformOperator: true);
        contextProvider.GetContext().Returns(admin);
        contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(admin);

        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        var unsupportedReader = new EventStoreAgentCommandStatusReader(_ => gateway);
        unsupportedReader.SupportsScope(ProviderCatalogIdentity.PlatformTenantId, ProviderCatalogAggregate.Domain).ShouldBeFalse();

        var operations = new EventStoreProviderCatalogOperations(
            contextProvider,
            new ProviderCatalogAdministrationOrchestrator(dispatcher, FixedProviderSecretReferenceObserver.Resolvable(ObservedAt)),
            new FakeReadModelStore(),
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = "statestore" }),
            new AgentCommandIdentityFactory(),
            gateway: gateway,
            statusReader: unsupportedReader);

        AgentOperationResult<ProviderCatalogCommandAcceptance> createResult = await operations.CreateEntryAsync(
            CreateCommand(Handle), new AgentOperationOptions(CorrelationId, MessageId));

        createResult.Status.ShouldBe(AgentOperationStatus.Unavailable);
        createResult.CorrelationId.ShouldBe(CorrelationId);
        await dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);
    }

    private static ProviderCatalogAdministrationRequest Request(IReadOnlyDictionary<string, string>? clientExtensions = null)
        => new(MessageId, CorrelationId, "tenant-a", "operator", IsProviderAdmin: true, clientExtensions, IsPlatformOperator: true);

    private static CreateProviderModelEntry CreateCommand(string? configurationReferenceId)
        => new(
            "openai",
            "gpt-4o",
            "OpenAI GPT-4o",
            Enabled: true,
            SupportsTextGeneration: true,
            128_000,
            16_000,
            new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.Streaming,
            configurationReferenceId,
            new ProviderModelPricing("USD", 0.002m, 0.008m, 0),
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1, ObservedAt));

    private static UpdateProviderModelEntry UpdateCommand(string? configurationReferenceId, string displayLabel)
        => new(
            "openai",
            "gpt-4o",
            displayLabel,
            SupportsTextGeneration: true,
            128_000,
            16_000,
            new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.Streaming,
            configurationReferenceId,
            new ProviderModelPricing("USD", 0.002m, 0.008m, 1),
            ExpectedCapabilityVersion: 1,
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1, ObservedAt));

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
