using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog.Events;
using Hexalith.Agents.ProviderCatalog;
using Hexalith.Agents.Server.Application.Agents;
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.Agents.TenantProviderEnablement;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Story 5.25 (R8, R10, R13, R14, R18): verifies legacy catalog migration enforces the scoped
/// <c>system</c>/<c>provider-catalog</c> command-status gate before dispatch, records server-observed
/// <see cref="ProviderConfigurationState"/> (<c>NotConfigured</c> for unobserved/negative handles and
/// <c>Configured</c> only for <c>Resolvable</c> handles), leaves frozen legacy catalogs untouched, repeats
/// idempotently as zero-dispatch <c>NoOp</c>, and surfaces migrated <c>NotConfigured</c> entries to tenants as
/// <c>PlatformNotReady</c>.
/// </summary>
public sealed class ProviderCatalogMigrationSecretAndStatusGateTests
{
    private const string StoreName = "statestore";
    private static readonly DateTimeOffset ObservedAt = new(2026, 12, 26, 13, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("null")]
    [InlineData("deferred")]
    [InlineData("sdk-default")]
    public async Task Unsupported_system_command_status_scope_stops_with_unavailable_before_any_dispatch(string readerKind)
    {
        var store = new FakeReadModelStore();
        SeedLegacy(store, "tenant-a", LegacyEntry());
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        IAgentCommandStatusReader? statusReader = readerKind switch
        {
            "null" => null,
            "deferred" => new DeferredAgentCommandStatusReader(),
            "sdk-default" => new EventStoreAgentCommandStatusReader(_ => gateway),
            _ => throw new ArgumentOutOfRangeException(nameof(readerKind)),
        };

        var service = new ProviderCatalogMigrationService(
            new ProviderCatalogAdministrationOrchestrator(dispatcher, FixedProviderSecretReferenceObserver.Resolvable(ObservedAt)),
            OperatorContext(),
            new AgentCommandIdentityFactory(),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            gateway: gateway,
            statusReader: statusReader);

        ProviderCatalogMigrationResult result = await service.MigrateAsync(["tenant-a"]);

        result.ShouldBe(new ProviderCatalogMigrationResult("Unavailable", 0, 0));
        await dispatcher.DidNotReceiveWithAnyArgs().DispatchAsync(default!, default);
        await gateway.DidNotReceiveWithAnyArgs().ReadStreamAsync(default!, default);
    }

    [Theory]
    [InlineData(ProviderSecretObservationOutcome.Missing, ProviderConfigurationState.NotConfigured)]
    [InlineData(ProviderSecretObservationOutcome.Denied, ProviderConfigurationState.NotConfigured)]
    [InlineData(ProviderSecretObservationOutcome.Unresolved, ProviderConfigurationState.NotConfigured)]
    [InlineData(ProviderSecretObservationOutcome.Unavailable, ProviderConfigurationState.NotConfigured)]
    [InlineData(ProviderSecretObservationOutcome.Resolvable, ProviderConfigurationState.Configured)]
    public async Task Migration_records_server_observed_configuration_state_preserves_legacy_history_and_repeats_as_noop(
        ProviderSecretObservationOutcome observationOutcome,
        ProviderConfigurationState expectedState)
    {
        var store = new FakeReadModelStore();
        ProviderCatalogEntryView legacyEntry = LegacyEntry();
        SeedLegacy(store, "tenant-a", legacyEntry);
        string legacySnapshotBefore = JsonSerializer.Serialize(
            store.Snapshot<ProviderCatalogReadModel>(StoreName, ProviderCatalogReadModelAddresses.Detail("tenant-a")));

        var sent = new List<AgentCommandIntent>();
        var targetHeads = new Dictionary<string, long>(StringComparer.Ordinal);
        IEventStoreGatewayClient gateway = CreateGateway(store, sent, targetHeads);
        IAgentCommandDispatcher dispatcher = CreateDispatcher(store, sent, targetHeads);
        var observer = FixedProviderSecretReferenceObserver.WithOutcome(observationOutcome, ObservedAt);

        var service = new ProviderCatalogMigrationService(
            new ProviderCatalogAdministrationOrchestrator(dispatcher, observer),
            OperatorContext(),
            new AgentCommandIdentityFactory(),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            gateway: gateway,
            statusReader: new CapableProviderCommandStatusReader(gateway));

        ProviderCatalogMigrationResult first = await service.MigrateAsync(["tenant-a"]);

        first.ShouldBe(new ProviderCatalogMigrationResult("ProjectionConfirmed", 1, 1));
        sent.Select(command => command.CommandType)
            .ShouldBe([nameof(CreateProviderModelEntry), nameof(SetTenantProviderModelEnablement)]);

        ProviderCatalogReadModel platform = store
            .Snapshot<ProviderCatalogReadModel>(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId))
            .ShouldNotBeNull();
        ProviderCatalogEntryView migrated = platform.Entries.ShouldHaveSingleItem();
        migrated.ConfigurationState.ShouldBe(expectedState);
        migrated.ConfigurationReferenceId.ShouldBe("cfg-openai-gpt4o");
        migrated.MigratedFrom.ShouldBe($"legacy:provider-model:{ProviderCatalogIdentity.EntryId("openai", "gpt-4o")}");
        migrated.IsSelectableForNewActiveUse.ShouldBe(expectedState == ProviderConfigurationState.Configured);

        // Frozen legacy read model is strictly unaltered.
        string legacySnapshotAfter = JsonSerializer.Serialize(
            store.Snapshot<ProviderCatalogReadModel>(StoreName, ProviderCatalogReadModelAddresses.Detail("tenant-a")));
        legacySnapshotAfter.ShouldBe(legacySnapshotBefore);

        // Tenant catalog inspection sees PlatformNotReady when migrated unobserved/not-configured, without secret disclosure.
        TenantProviderEnablementReadModel tenantModel = store
            .Snapshot<TenantProviderEnablementReadModel>(StoreName, TenantProviderEnablementReadModelAddresses.Detail("tenant-a"))
            .ShouldNotBeNull();
        TenantProviderCatalogInspectionResult tenantView = TenantProviderCatalogViewFactory.CreateEntry(
            platform, tenantModel, authorized: true, "openai", "gpt-4o", ObservedAt);
        tenantView.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        TenantProviderCatalogEntryView tenantEntry = tenantView.Entries.ShouldHaveSingleItem();
        if (expectedState == ProviderConfigurationState.NotConfigured)
        {
            tenantEntry.IsSelectableForNewActiveUse.ShouldBeFalse();
            tenantEntry.DataHandlingStatus.ShouldBe("PlatformNotReady");
            string serializedTenant = JsonSerializer.Serialize(tenantView);
            serializedTenant.ShouldNotContain("cfg-openai-gpt4o");
            serializedTenant.ShouldNotContain("NotConfigured");
        }

        // Exact repeat run after confirmed cutover returns zero-dispatch NoOp.
        int dispatchedBeforeRepeat = sent.Count;
        ProviderCatalogMigrationResult repeat = await service.MigrateAsync(["tenant-a"]);
        repeat.ShouldBe(new ProviderCatalogMigrationResult("NoOp", 0, 0));
        sent.Count.ShouldBe(dispatchedBeforeRepeat);
    }

    [Fact]
    public async Task Default_unobserved_migration_with_no_observer_override_records_not_configured_and_repeats_as_noop()
    {
        var store = new FakeReadModelStore();
        SeedLegacy(store, "tenant-a", LegacyEntry());
        var sent = new List<AgentCommandIntent>();
        var targetHeads = new Dictionary<string, long>(StringComparer.Ordinal);
        IEventStoreGatewayClient gateway = CreateGateway(store, sent, targetHeads);
        IAgentCommandDispatcher dispatcher = CreateDispatcher(store, sent, targetHeads);

        var service = new ProviderCatalogMigrationService(
            new ProviderCatalogAdministrationOrchestrator(dispatcher),
            OperatorContext(),
            new AgentCommandIdentityFactory(),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            gateway: gateway,
            statusReader: new CapableProviderCommandStatusReader(gateway));

        ProviderCatalogMigrationResult first = await service.MigrateAsync(["tenant-a"]);
        first.ShouldBe(new ProviderCatalogMigrationResult("ProjectionConfirmed", 1, 1));

        ProviderCatalogEntryView migrated = store
            .Snapshot<ProviderCatalogReadModel>(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId))
            .ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        migrated.ConfigurationState.ShouldBe(ProviderConfigurationState.NotConfigured);

        ProviderCatalogMigrationResult repeat = await service.MigrateAsync(["tenant-a"]);
        repeat.ShouldBe(new ProviderCatalogMigrationResult("NoOp", 0, 0));
        sent.Count.ShouldBe(2);
    }

    private static IAgentAdministrationContextProvider OperatorContext()
    {
        IAgentAdministrationContextProvider context = Substitute.For<IAgentAdministrationContextProvider>();
        var actor = new AgentAdministrationContext("tenant-a", "operator", IsAgentsAdmin: false, IsPlatformOperator: true);
        context.GetContext().Returns(actor);
        context.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(actor);
        return context;
    }

    private static IEventStoreGatewayClient CreateGateway(
        FakeReadModelStore store,
        List<AgentCommandIntent> sent,
        Dictionary<string, long> targetHeads)
    {
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                bool isLegacy = request.Domain == ProviderCatalogAggregate.Domain
                    && !string.Equals(request.Tenant, ProviderCatalogIdentity.PlatformTenantId, StringComparison.Ordinal);
                long head = isLegacy
                    ? store.Snapshot<ProviderCatalogReadModel>(StoreName, ProviderCatalogReadModelAddresses.Detail(request.Tenant))?.LastSequenceNumber ?? 0
                    : targetHeads.GetValueOrDefault($"{request.Tenant}/{request.Domain}/{request.AggregateId}");
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, head, 0, false, null));
            });
        gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string tenantId = call.ArgAt<string>(0);
                string messageId = call.ArgAt<string>(1);
                AgentCommandIntent? command = sent.FirstOrDefault(item => item.TenantId == tenantId && item.MessageId == messageId);
                return command is null ? null : new CommandStatusQueryResponse(
                    command.CorrelationId, nameof(CommandStatus.Completed), (int)CommandStatus.Completed, MessageId: command.MessageId)
                {
                    TenantId = command.TenantId,
                    Domain = command.Domain,
                    EventCount = 1,
                };
            });
        return gateway;
    }

    private static IAgentCommandDispatcher CreateDispatcher(
        FakeReadModelStore store,
        List<AgentCommandIntent> sent,
        Dictionary<string, long> targetHeads)
    {
        IAgentCommandDispatcher dispatcher = Substitute.For<IAgentCommandDispatcher>();
        dispatcher.DispatchAsync(Arg.Any<AgentCommandIntent>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                AgentCommandIntent intent = call.Arg<AgentCommandIntent>();
                sent.Add(intent);
                if (intent.CommandType == nameof(CreateProviderModelEntry))
                {
                    CreateProviderModelEntry command = JsonSerializer.Deserialize<CreateProviderModelEntry>(intent.Payload).ShouldNotBeNull();
                    var envelope = new CommandEnvelope(intent.MessageId, intent.TenantId, intent.Domain, intent.AggregateId,
                        intent.CommandType, intent.Payload, intent.CorrelationId, intent.CausationId, intent.UserId, intent.Extensions);
                    DomainResult handled = ProviderCatalogAggregate.Handle(command, null, envelope);
                    ProviderModelEntryCreated created = handled.Events.ShouldHaveSingleItem().ShouldBeOfType<ProviderModelEntryCreated>();
                    string key = ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId);
                    ProviderCatalogReadModel model = store.Snapshot<ProviderCatalogReadModel>(StoreName, key)
                        ?? new ProviderCatalogReadModel
                        {
                            CatalogId = ProviderCatalogIdentity.PlatformTenantId,
                            TenantId = ProviderCatalogIdentity.PlatformTenantId,
                        };
                    var state = new ProviderCatalogState();
                    state.Apply(created);
                    model.Entries.Add(ProviderCatalogInspection.ToView(state.Entries.Single().Value));
                    string headKey = $"{intent.TenantId}/{intent.Domain}/{intent.AggregateId}";
                    model.StreamSequences[intent.AggregateId] = targetHeads[headKey] = targetHeads.GetValueOrDefault(headKey) + 1;
                    model.StreamCommandMessageIds[intent.AggregateId] = [intent.MessageId];
                    store.Seed(StoreName, key, model);
                }
                else if (intent.CommandType == nameof(SetTenantProviderModelEnablement))
                {
                    SetTenantProviderModelEnablement command = JsonSerializer.Deserialize<SetTenantProviderModelEnablement>(intent.Payload).ShouldNotBeNull();
                    string key = TenantProviderEnablementReadModelAddresses.Detail(command.TenantId);
                    TenantProviderEnablementReadModel model = store.Snapshot<TenantProviderEnablementReadModel>(StoreName, key)
                        ?? new TenantProviderEnablementReadModel();
                    model.State.Apply(new TenantProviderModelEnablementSet(command.TenantId, command.ProviderId,
                        command.ModelId, command.Enabled, model.State.Revision + 1, "operator", command.MigratedFrom));
                    string headKey = $"{intent.TenantId}/{intent.Domain}/{intent.AggregateId}";
                    model.LastSequenceNumber = targetHeads[headKey] = targetHeads.GetValueOrDefault(headKey) + 1;
                    model.ProjectedCommandMessageIds.Add(intent.MessageId);
                    store.Seed(StoreName, key, model);
                }

                return Task.FromResult(new SubmitCommandResponse(intent.CorrelationId, null, intent.MessageId));
            });
        return dispatcher;
    }

    private static void SeedLegacy(FakeReadModelStore store, string tenantId, ProviderCatalogEntryView entry)
        => store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(tenantId),
            new ProviderCatalogReadModel
            {
                CatalogId = tenantId,
                TenantId = tenantId,
                Entries = [entry],
                LastSequenceNumber = 1,
                StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal) { [tenantId] = 1 },
            });

    private static ProviderCatalogEntryView LegacyEntry()
        => new(
            "openai",
            "gpt-4o",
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
            new ProviderModelPricing("USD", 0.002m, 0.008m, 2),
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v2", 2, ObservedAt));
}
