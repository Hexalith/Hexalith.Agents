namespace Hexalith.Agents.Server.Tests;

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
using Hexalith.Agents.Server.Ports;
using Hexalith.Agents.Server.Projections;
using Hexalith.Agents.TenantProviderEnablement;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

/// <summary>
/// Live public catalog surface (Story 5.3): accepted writes return a structured identity, reads serve the
/// projected catalog, and unauthorized callers learn nothing.
/// </summary>
public sealed class EventStoreProviderCatalogOperationsTests
{
    private const string TenantId = "acme";
    private const string StoreName = "statestore";
    private const string MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string CorrelationId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";

    private readonly FakeReadModelStore _store = new();
    private readonly IEventStoreGatewayClient _gateway = Substitute.For<IEventStoreGatewayClient>();
    private readonly IAgentAdministrationContextProvider _contextProvider = Substitute.For<IAgentAdministrationContextProvider>();
    private readonly List<SubmitCommandRequest> _submitted = [];

    public EventStoreProviderCatalogOperationsTests()
    {
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "admin-user", IsAgentsAdmin: true, IsPlatformOperator: true));
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());
        _ = _gateway
            .SubmitCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                SubmitCommandRequest request = call.Arg<SubmitCommandRequest>();
                _submitted.Add(request);
                return new SubmitCommandResponse(request.CorrelationId!, null, request.MessageId);
            });
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                SubmitCommandRequest? request = _submitted.FirstOrDefault(item => item.MessageId == call.ArgAt<string>(1));
                return request is null ? null : new CommandStatusQueryResponse(request.CorrelationId!,
                    nameof(CommandStatus.Received), (int)CommandStatus.Received, MessageId: request.MessageId)
                {
                    TenantId = request.Tenant,
                    Domain = request.Domain,
                };
            });
        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                long latest = request.Domain == TenantProviderEnablementAggregate.Domain
                    ? _store.Snapshot<TenantProviderEnablementReadModel>(StoreName,
                        TenantProviderEnablementReadModelAddresses.Detail(request.Tenant))?.LastSequenceNumber ?? 0
                    : _store.Snapshot<ProviderCatalogReadModel>(StoreName,
                        ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId))?
                        .StreamSequences.GetValueOrDefault(request.AggregateId ?? string.Empty) ?? 0;
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, latest, 0, false, null));
            });
    }

    [Theory]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAW", true, AgentOperationStatus.Succeeded)]
    [InlineData("invalid", true, AgentOperationStatus.ValidationFailed)]
    [InlineData("01arz3ndektsv4rrffq69g5faw", true, AgentOperationStatus.ValidationFailed)]
    [InlineData("invalid", false, AgentOperationStatus.NotAuthorized)]
    public async Task OutcomeCorrelationValidationPreservesAuthorizationPrecedence(string correlation, bool authorized, AgentOperationStatus expected)
    {
        if (!authorized)
        {
            _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "user", IsAgentsAdmin: false));
        }
        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations().GetCommandWriteOutcomeAsync(
            ProviderCatalogIdentity.PlatformTenantId, MessageId, new AgentOperationOptions(correlation));
        result.Status.ShouldBe(expected);
        result.CorrelationId.ShouldBe(correlation == CorrelationId ? CorrelationId : null);
        if (expected == AgentOperationStatus.Succeeded)
        {
            await _gateway.Received(1).GetWorkloadCommandStatusAsync(Arg.Any<string>(), MessageId, Arg.Any<CancellationToken>());
        }
        else
        {
            await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
        }
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("01arz3ndektsv4rrffq69g5faw")]
    public async Task LegacyOutcomeRejectionDiscardsMalformedCorrelation(string correlation)
    {
#pragma warning disable CS0618 // Verify the retained deprecated operation's rejection contract.
        var result = await Operations().GetCommandOutcomeAsync("system", MessageId, new AgentOperationOptions(correlation));
#pragma warning restore CS0618
        result.Status.ShouldBe(AgentOperationStatus.Rejected);
        result.CorrelationId.ShouldBeNull();
        await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
    }

    [Theory]
    [InlineData("enablement", "01ARZ3NDEKTSV4RRFFQ69G5FAW", true, true)]
    [InlineData("enablement", null, true, true)]
    [InlineData("enablement", "", true, false)]
    [InlineData("enablement", "not-a-ulid", true, false)]
    [InlineData("enablement", "01arz3ndektsv4rrffq69g5faw", true, false)]
    [InlineData("enablement", "   ", true, false)]
    [InlineData("enablement", "not-a-ulid", false, false)]
    [InlineData("enablement", "", false, false)]
    [InlineData("enablement", "01ARZ3NDEKTSV4RRFFQ69G5FAW", false, true)]
    [InlineData("platform-list", "01ARZ3NDEKTSV4RRFFQ69G5FAW", true, true)]
    [InlineData("platform-list", null, true, true)]
    [InlineData("platform-list", "", true, false)]
    [InlineData("platform-list", "not-a-ulid", true, false)]
    [InlineData("platform-list", "01arz3ndektsv4rrffq69g5faw", true, false)]
    [InlineData("platform-list", "not-a-ulid", false, false)]
    [InlineData("platform-list", "01ARZ3NDEKTSV4RRFFQ69G5FAW", false, true)]
    [InlineData("platform-entry", "01ARZ3NDEKTSV4RRFFQ69G5FAW", true, true)]
    [InlineData("platform-entry", "not-a-ulid", true, false)]
    [InlineData("platform-entry", "not-a-ulid", false, false)]
    [InlineData("platform-entry", "01ARZ3NDEKTSV4RRFFQ69G5FAW", false, true)]
    [InlineData("tenant-list", "01ARZ3NDEKTSV4RRFFQ69G5FAW", true, true)]
    [InlineData("tenant-list", null, true, true)]
    [InlineData("tenant-list", "", true, false)]
    [InlineData("tenant-list", "not-a-ulid", true, false)]
    [InlineData("tenant-list", "01arz3ndektsv4rrffq69g5faw", true, false)]
    [InlineData("tenant-list", "not-a-ulid", false, false)]
    [InlineData("tenant-list", "01ARZ3NDEKTSV4RRFFQ69G5FAW", false, true)]
    [InlineData("tenant-entry", "01ARZ3NDEKTSV4RRFFQ69G5FAW", true, true)]
    [InlineData("tenant-entry", "not-a-ulid", true, false)]
    [InlineData("tenant-entry", "not-a-ulid", false, false)]
    [InlineData("tenant-entry", "01ARZ3NDEKTSV4RRFFQ69G5FAW", false, true)]
    public async Task ReadCorrelationValidationEnforcesCanonicalUlidsAndPreservesAuthorizationPrecedence(
        string readPath, string? correlation, bool authorized, bool validOrAbsent)
    {
        if (!authorized)
        {
            _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "user", IsAgentsAdmin: false, IsPlatformOperator: false));
        }

        IReadModelStore store = Substitute.For<IReadModelStore>();
        store.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<ProviderCatalogReadModel>(null, null));
        store.GetAsync<TenantProviderEnablementReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<TenantProviderEnablementReadModel>(null, null));
        var operations = new EventStoreProviderCatalogOperations(
            _contextProvider,
            new ProviderCatalogAdministrationOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            new AgentCommandIdentityFactory(),
            new Story54TimeProvider(),
            _gateway);
        var options = new AgentOperationOptions(correlation);

        AgentOperationStatus status;
        ProviderCatalogInspectionStatus? inspectionStatus = null;
        string? echoedCorrelation;
        switch (readPath)
        {
            case "enablement":
            {
                AgentOperationResult<TenantProviderEnablementInspectionResult> result =
                    await operations.GetTenantEnablementAsync(TenantId, "openai", "gpt-4o", options);
                status = result.Status;
                inspectionStatus = result.Value?.Status;
                echoedCorrelation = result.CorrelationId;
                break;
            }
            case "platform-list":
            {
                AgentOperationResult<ProviderCatalogInspectionResult> result =
                    await operations.ListEntriesAsync(includeDisabled: true, options: options);
                status = result.Status;
                inspectionStatus = result.Value?.Status;
                echoedCorrelation = result.CorrelationId;
                break;
            }
            case "platform-entry":
            {
                AgentOperationResult<ProviderCatalogInspectionResult> result =
                    await operations.GetEntryAsync("openai", "gpt-4o", options: options);
                status = result.Status;
                inspectionStatus = result.Value?.Status;
                echoedCorrelation = result.CorrelationId;
                break;
            }
            case "tenant-list":
            {
                AgentOperationResult<TenantProviderCatalogInspectionResult> result =
                    await operations.ListTenantEntriesAsync(includeDisabled: true, options: options);
                status = result.Status;
                inspectionStatus = result.Value?.Status;
                echoedCorrelation = result.CorrelationId;
                break;
            }
            default:
            {
                AgentOperationResult<TenantProviderCatalogInspectionResult> result =
                    await operations.GetTenantEntryAsync("openai", "gpt-4o", options: options);
                status = result.Status;
                inspectionStatus = result.Value?.Status;
                echoedCorrelation = result.CorrelationId;
                break;
            }
        }

        if (!authorized)
        {
            status.ShouldBe(AgentOperationStatus.Succeeded);
            inspectionStatus.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
            echoedCorrelation.ShouldBe(validOrAbsent ? correlation : null);
            store.ReceivedCalls().ShouldBeEmpty();
            _gateway.ReceivedCalls().ShouldBeEmpty();
        }
        else if (!validOrAbsent)
        {
            status.ShouldBe(AgentOperationStatus.ValidationFailed);
            inspectionStatus.ShouldBeNull();
            echoedCorrelation.ShouldBeNull();
            store.ReceivedCalls().ShouldBeEmpty();
            _gateway.ReceivedCalls().ShouldBeEmpty();
        }
        else
        {
            status.ShouldBe(AgentOperationStatus.Succeeded);
            echoedCorrelation.ShouldBe(correlation);
        }
    }

    [Theory]
    [InlineData("not-a-ulid", null)]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    public async Task SystemTenantEnablementReadSanitizesCorrelation(string correlation, string? expectedCorrelation)
    {
        IReadModelStore store = Substitute.For<IReadModelStore>();
        var operations = new EventStoreProviderCatalogOperations(
            _contextProvider,
            new ProviderCatalogAdministrationOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            new AgentCommandIdentityFactory(),
            new Story54TimeProvider(),
            _gateway);

        AgentOperationResult<TenantProviderEnablementInspectionResult> result =
            await operations.GetTenantEnablementAsync(
                ProviderCatalogIdentity.PlatformTenantId, "openai", "gpt-4o",
                new AgentOperationOptions(correlation));

        result.Status.ShouldBe(AgentOperationStatus.Succeeded);
        result.Value.ShouldNotBeNull().Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
        result.CorrelationId.ShouldBe(expectedCorrelation);
        store.ReceivedCalls().ShouldBeEmpty();
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("tenant-list", "not-a-ulid", null)]
    [InlineData("tenant-list", "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    [InlineData("tenant-entry", "not-a-ulid", null)]
    [InlineData("tenant-entry", "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    public async Task SystemContextTenantCatalogReadSanitizesCorrelation(string readPath, string correlation, string? expectedCorrelation)
    {
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(
            ProviderCatalogIdentity.PlatformTenantId, "admin-user", IsAgentsAdmin: true, IsPlatformOperator: true));
        IReadModelStore store = Substitute.For<IReadModelStore>();
        var operations = new EventStoreProviderCatalogOperations(
            _contextProvider,
            new ProviderCatalogAdministrationOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            new AgentCommandIdentityFactory(),
            new Story54TimeProvider(),
            _gateway);

        AgentOperationResult<TenantProviderCatalogInspectionResult> result = readPath == "tenant-list"
            ? await operations.ListTenantEntriesAsync(includeDisabled: true, new AgentOperationOptions(correlation))
            : await operations.GetTenantEntryAsync("openai", "gpt-4o", new AgentOperationOptions(correlation));

        result.Status.ShouldBe(AgentOperationStatus.Succeeded);
        result.Value.ShouldNotBeNull().Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
        result.CorrelationId.ShouldBe(expectedCorrelation);
        store.ReceivedCalls().ShouldBeEmpty();
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("enablement")]
    [InlineData("platform-list")]
    [InlineData("tenant-list")]
    public async Task MidReadFailureEchoesCanonicalCorrelationId(string readPath)
    {
        IReadModelStore store = Substitute.For<IReadModelStore>();
        store.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<ProviderCatalogReadModel>>>(_ => throw new InvalidOperationException("store-fault"));
        store.GetAsync<TenantProviderEnablementReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<TenantProviderEnablementReadModel>>>(_ => throw new InvalidOperationException("store-fault"));
        var operations = new EventStoreProviderCatalogOperations(
            _contextProvider,
            new ProviderCatalogAdministrationOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            new AgentCommandIdentityFactory(),
            new Story54TimeProvider(),
            _gateway);
        var options = new AgentOperationOptions(CorrelationId);

        if (readPath == "enablement")
        {
            AgentOperationResult<TenantProviderEnablementInspectionResult> result =
                await operations.GetTenantEnablementAsync(TenantId, "openai", "gpt-4o", options);
            result.Status.ShouldBe(AgentOperationStatus.Unavailable);
            result.CorrelationId.ShouldBe(CorrelationId);
        }
        else if (readPath == "platform-list")
        {
            AgentOperationResult<ProviderCatalogInspectionResult> result =
                await operations.ListEntriesAsync(includeDisabled: true, options: options);
            result.Status.ShouldBe(AgentOperationStatus.Unavailable);
            result.CorrelationId.ShouldBe(CorrelationId);
        }
        else
        {
            AgentOperationResult<TenantProviderCatalogInspectionResult> result =
                await operations.ListTenantEntriesAsync(includeDisabled: true, options);
            result.Status.ShouldBe(AgentOperationStatus.Unavailable);
            result.CorrelationId.ShouldBe(CorrelationId);
        }
    }

    [Theory]
    [InlineData("platform-list", "", "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    [InlineData("platform-list", "   ", "not-a-ulid", null)]
    [InlineData("platform-list", "", "", null)]
    [InlineData("platform-list", "", " ", null)]
    [InlineData("platform-list", "", "01arz3ndektsv4rrffq69g5faw", null)]
    [InlineData("platform-list", null, "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    [InlineData("platform-list", null, "not-a-ulid", null)]
    [InlineData("platform-list", "", null, null)]
    [InlineData("platform-entry", "", "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    [InlineData("platform-entry", "   ", "not-a-ulid", null)]
    [InlineData("platform-entry", "", "", null)]
    [InlineData("platform-entry", "", " ", null)]
    [InlineData("platform-entry", "", "01arz3ndektsv4rrffq69g5faw", null)]
    [InlineData("platform-entry", null, "01ARZ3NDEKTSV4RRFFQ69G5FAW", "01ARZ3NDEKTSV4RRFFQ69G5FAW")]
    [InlineData("platform-entry", null, "not-a-ulid", null)]
    [InlineData("platform-entry", " ", null, null)]
    public async Task BlankActorUserIdDeniesPlatformCatalogReadBeforeCorrelationOrStoreAccess(
        string readPath, string? actorUserId, string? correlation, string? expectedCorrelation)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset now = clock.GetUtcNow();
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(
            ProviderCatalogIdentity.PlatformTenantId, actorUserId!, IsAgentsAdmin: false, IsPlatformOperator: true)
        {
            Authority = new AgentAuthorityValidity(clock, now, now.AddMinutes(5)),
        });
        IReadModelStore store = Substitute.For<IReadModelStore>();
        var operations = new EventStoreProviderCatalogOperations(
            _contextProvider,
            new ProviderCatalogAdministrationOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            new AgentCommandIdentityFactory(),
            clock,
            _gateway);
        AgentOperationOptions? options = correlation is null ? null : new AgentOperationOptions(correlation);

        AgentOperationResult<ProviderCatalogInspectionResult> result = readPath == "platform-list"
            ? await operations.ListEntriesAsync(includeDisabled: true, options: options)
            : await operations.GetEntryAsync("openai", "gpt-4o", options: options);

        result.Status.ShouldBe(AgentOperationStatus.Succeeded);
        result.Value.ShouldNotBeNull().Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
        result.Value.Entries.ShouldBeEmpty();
        result.CorrelationId.ShouldBe(expectedCorrelation);
        store.ReceivedCalls().ShouldBeEmpty();
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CanonicalCallerIdentitiesSurviveAnExactProviderWriteRetry()
    {
        IProviderCatalogOperations operations = Operations();
        var options = new AgentOperationOptions(CorrelationId, MessageId);

        AgentOperationResult<ProviderCatalogCommandAcceptance> first = await operations.CreateEntryAsync(CreateCommand(), options);
        AgentOperationResult<ProviderCatalogCommandAcceptance> retry = await operations.CreateEntryAsync(CreateCommand(), options);

        first.Value.ShouldNotBeNull().MessageId.ShouldBe(MessageId);
        retry.Value.ShouldNotBeNull().ShouldBe(first.Value);
        _submitted.Count.ShouldBe(2);
        foreach (SubmitCommandRequest request in _submitted)
        {
            request.MessageId.ShouldBe(MessageId);
            request.IdempotencyKey.ShouldBe(MessageId);
            request.CorrelationId.ShouldBe(CorrelationId);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnsupportedStatusScopePreventsEveryPlatformMutation(bool sdk)
    {
        IAgentCommandStatusReader reader = sdk ? new EventStoreAgentCommandStatusReader(_ => _gateway) : new DeferredAgentCommandStatusReader();
        IProviderCatalogOperations operations = Operations(statusReader: reader);
        reader.SupportsScope("system", "provider-catalog").ShouldBeFalse();
        (await operations.CreateEntryAsync(CreateCommand())).Status.ShouldBe(AgentOperationStatus.Unavailable);
        (await operations.UpdateEntryAsync(new UpdateProviderModelEntry("openai", "gpt", "model", true, 1000, 100, new ProviderModelTimeoutPolicy(30_000, 3),
            ProviderModelCapabilityFlags.None, "config", new ProviderModelPricing("USD", 1m, 1m, 1), 1))).Status.ShouldBe(AgentOperationStatus.Unavailable);
        (await operations.EnableEntryAsync(new EnableProviderModelEntry("openai", "gpt"))).Status.ShouldBe(AgentOperationStatus.Unavailable);
        (await operations.DisableEntryAsync(new DisableProviderModelEntry("openai", "gpt"))).Status.ShouldBe(AgentOperationStatus.Unavailable);
        _submitted.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("enable")]
    [InlineData("disable")]
    public async Task InvalidProviderWriteIdentityPrecedesStatusScope(string write)
    {
        IAgentCommandStatusReader reader = Substitute.For<IAgentCommandStatusReader>();
        IAgentCommandIdentityFactory identities = Substitute.For<IAgentCommandIdentityFactory>();
        IProviderCatalogOperations operations = Operations(identityFactory: identities, statusReader: reader);

        AgentOperationResult<ProviderCatalogCommandAcceptance> invalidCorrelation =
            await WriteProviderAsync(write, new AgentOperationOptions("", MessageId), operations);
        AgentOperationResult<ProviderCatalogCommandAcceptance> invalidKey =
            await WriteProviderAsync(write, new AgentOperationOptions(CorrelationId, "malformed"), operations);

        invalidCorrelation.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        invalidCorrelation.CorrelationId.ShouldBeNull();
        invalidKey.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        invalidKey.CorrelationId.ShouldBe(CorrelationId);
        reader.ReceivedCalls().ShouldBeEmpty();

        (await WriteProviderAsync(write, null, operations)).Status.ShouldBe(AgentOperationStatus.Unavailable);
        AgentOperationResult<ProviderCatalogCommandAcceptance> canonical =
            await WriteProviderAsync(write, new AgentOperationOptions(CorrelationId, MessageId), operations);
        canonical.Status.ShouldBe(AgentOperationStatus.Unavailable);
        canonical.CorrelationId.ShouldBe(CorrelationId);
        reader.Received(2).SupportsScope("system", "provider-catalog");
        reader.ReceivedCalls().Count().ShouldBe(2);
        identities.ReceivedCalls().ShouldBeEmpty();
        _submitted.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlatformWriteGeneratesOnlyTheOmittedIdentity(bool omitCorrelation)
    {
        const string generated = "01ARZ3NDEKTSV4RRFFQ69G5FAX";
        IAgentCommandIdentityFactory identities = Substitute.For<IAgentCommandIdentityFactory>();
        identities.NewCorrelationId().Returns(generated);
        identities.NewMessageId().Returns(generated);
        identities.ClearReceivedCalls();
        IProviderCatalogOperations operations = Operations(identityFactory: identities);
        var options = new AgentOperationOptions(
            CorrelationId: omitCorrelation ? null : CorrelationId,
            IdempotencyKey: omitCorrelation ? MessageId : null);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await operations.CreateEntryAsync(CreateCommand(), options);

        ProviderCatalogCommandAcceptance acceptance = result.Value.ShouldNotBeNull();
        acceptance.MessageId.ShouldBe(omitCorrelation ? MessageId : generated);
        acceptance.CorrelationId.ShouldBe(omitCorrelation ? generated : CorrelationId);
        SubmitCommandRequest request = _submitted.ShouldHaveSingleItem();
        request.MessageId.ShouldBe(acceptance.MessageId);
        request.CorrelationId.ShouldBe(acceptance.CorrelationId);
        identities.ReceivedCalls().ShouldHaveSingleItem().GetMethodInfo().Name.ShouldBe(
            omitCorrelation ? nameof(IAgentCommandIdentityFactory.NewCorrelationId) : nameof(IAgentCommandIdentityFactory.NewMessageId));
    }

    [Fact]
    public async Task AuthorizationPrecedesCapabilityDisclosure()
    {
        IAgentCommandStatusReader reader = Substitute.For<IAgentCommandStatusReader>();
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "user", IsAgentsAdmin: false));
        IProviderCatalogOperations operations = Operations(statusReader: reader);
        (await WriteProviderAsync("create", null, operations)).Status.ShouldBe(AgentOperationStatus.NotAuthorized);
        (await WriteProviderAsync("update", null, operations)).Status.ShouldBe(AgentOperationStatus.NotAuthorized);
        (await WriteProviderAsync("create", new AgentOperationOptions("", MessageId), operations))
            .Status.ShouldBe(AgentOperationStatus.NotAuthorized);
        (await WriteProviderAsync("update", new AgentOperationOptions(CorrelationId, "malformed"), operations))
            .Status.ShouldBe(AgentOperationStatus.NotAuthorized);
        reader.ReceivedCalls().ShouldBeEmpty();
        _submitted.ShouldBeEmpty();
    }

    public static TheoryData<string, bool, string, bool> InvalidProviderWriteIdentities()
    {
        TheoryData<string, bool, string, bool> data = [];
        foreach (string write in new[] { "create", "update", "enable", "disable", "enablement", "decision" })
        {
            foreach (bool correlation in new[] { false, true })
            {
                foreach (string invalid in new[] { "", "malformed", " ", "01arz3ndektsv4rrffq69g5fav",
                    "81ARZ3NDEKTSV4RRFFQ69G5FAV", "e1192d81-7cc3-4006-af00-f264f58e9961" })
                {
                    data.Add(write, correlation, invalid, true);
                    if (!correlation)
                    {
                        data.Add(write, false, invalid, false);
                    }
                }
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidProviderWriteIdentities))]
    public async Task InvalidProviderWriteIdentityCannotDispatchOrReadStatus(
        string write, bool correlation, string invalid, bool hasCorrelation)
    {
        IAgentCommandIdentityFactory identities = Substitute.For<IAgentCommandIdentityFactory>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        IProviderCatalogOperations operations = Operations(identityFactory: identities, statusReader: statusReader);
        var options = new AgentOperationOptions(correlation ? invalid : hasCorrelation ? CorrelationId : null,
            correlation ? MessageId : invalid);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await WriteProviderAsync(write, options, operations);

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        result.CorrelationId.ShouldBe(!correlation && hasCorrelation ? CorrelationId : null);
        identities.ReceivedCalls().ShouldBeEmpty();
        statusReader.ReceivedCalls().ShouldBeEmpty();
        _store.GetCount.ShouldBe(0);
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidTenantWriteIdentityPrecedesDependencyReads(bool correlation)
    {
        var store = Substitute.For<IReadModelStore>();
        store.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<ReadModelEntry<ProviderCatalogReadModel>>>(_ => throw new InvalidOperationException("Store unavailable"));
        var options = new AgentOperationOptions(correlation ? "" : CorrelationId, correlation ? MessageId : "");

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations(store).SetTenantEnablementAsync(
            new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0, null), options);

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        await store.DidNotReceiveWithAnyArgs().GetAsync<ProviderCatalogReadModel>(default!, default!, default);
        await _gateway.DidNotReceiveWithAnyArgs().ReadStreamAsync(default!, default);
        await _gateway.DidNotReceiveWithAnyArgs().SubmitCommandAsync(default!, default);
    }

    public static TheoryData<string, string?> UnauthorizedProviderWriteCorrelations()
    {
        TheoryData<string, string?> data = [];
        foreach (string write in new[] { "create", "update", "enable", "disable", "enablement", "decision" })
        {
            foreach (string? correlation in new[] { CorrelationId, null, "", " ", "malformed", CorrelationId.ToLowerInvariant() })
            {
                data.Add(write, correlation);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(UnauthorizedProviderWriteCorrelations))]
    public async Task UnauthorizedProviderWriteEchoesOnlyCanonicalCorrelation(string write, string? correlation)
    {
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "user", IsAgentsAdmin: false));
        IAgentCommandIdentityFactory identities = Substitute.For<IAgentCommandIdentityFactory>();
        IAgentCommandStatusReader statusReader = Substitute.For<IAgentCommandStatusReader>();
        IProviderCatalogOperations operations = Operations(identityFactory: identities, statusReader: statusReader);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await WriteProviderAsync(write,
            new AgentOperationOptions(correlation, "unsafe-message"), operations);

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotAuthorized);
        result.CorrelationId.ShouldBe(correlation == CorrelationId ? CorrelationId : null);
        identities.ReceivedCalls().ShouldBeEmpty();
        statusReader.ReceivedCalls().ShouldBeEmpty();
        _store.GetCount.ShouldBe(0);
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidGeneratedProviderIdentityCannotReachDispatch(bool invalidCorrelation)
    {
        IAgentCommandIdentityFactory factory = Substitute.For<IAgentCommandIdentityFactory>();
        factory.NewCorrelationId().Returns(invalidCorrelation ? "invalid" : CorrelationId);
        factory.NewMessageId().Returns(invalidCorrelation ? MessageId : "invalid");

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations(identityFactory: factory)
            .CreateEntryAsync(CreateCommand());

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        await _gateway.DidNotReceiveWithAnyArgs().SubmitCommandAsync(default!, default);
        await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
    }

    [Theory]
    [InlineData("create", true)]
    [InlineData("create", false)]
    [InlineData("enablement", true)]
    [InlineData("enablement", false)]
    public async Task MismatchedProviderReceiptCannotConfirmOrQueryAnotherCommand(string write, bool correlation)
    {
        SeedTenantDecisionView();
        _gateway.SubmitCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                SubmitCommandRequest request = call.Arg<SubmitCommandRequest>();
                return new SubmitCommandResponse(correlation ? MessageId : request.CorrelationId!, null,
                    correlation ? request.MessageId : CorrelationId);
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await WriteProviderAsync(write,
            new AgentOperationOptions(CorrelationId, MessageId));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.UnableToVerify);
        result.Value.ShouldBeNull();
        await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
    }

    private ValueTask<AgentOperationResult<ProviderCatalogCommandAcceptance>> WriteProviderAsync(
        string write, AgentOperationOptions? options, IProviderCatalogOperations? operations = null)
    {
        operations ??= Operations();
        return write switch
        {
            "create" => operations.CreateEntryAsync(CreateCommand(), options),
            "update" => operations.UpdateEntryAsync(UpdateCommand(), options),
            "enable" => operations.EnableEntryAsync(new EnableProviderModelEntry("openai", "gpt-4o"), options),
            "disable" => operations.DisableEntryAsync(new DisableProviderModelEntry("openai", "gpt-4o"), options),
            "enablement" => operations.SetTenantEnablementAsync(new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0,
                SelectableEntry(1).DataHandling), options),
            "decision" => operations.DecideDataHandlingAsync(new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1,
                SelectableEntry(1).DataHandling.ShouldNotBeNull(), default), options),
            _ => throw new ArgumentException("Unknown test write.", nameof(write)),
        };
    }

    [Fact]
    public async Task CallerCancellationWinsWhenAStatusOverrideCancelsThenThrowsAnotherFailure()
    {
        using var cancellation = new CancellationTokenSource();
        IAgentCommandStatusReader reader = Substitute.For<IAgentCommandStatusReader>();
        reader.ReadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns<Task<CommandStatusQueryResponse?>>(_ =>
            {
                cancellation.Cancel();
                throw new InvalidOperationException("unrelated transport failure after cancellation");
            });
        OperationCanceledException failure = await Should.ThrowAsync<OperationCanceledException>(async () =>
            await Operations(statusReader: reader).GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId, MessageId,
                cancellationToken: cancellation.Token));
        failure.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public async Task StandaloneStatusCannotUseBlankReturnedCorrelationWithoutAnExpectedCorrelation(string? correlation)
    {
        _gateway.GetWorkloadCommandStatusAsync(ProviderCatalogIdentity.PlatformTenantId, MessageId, Arg.Any<CancellationToken>())
            .Returns(new CommandStatusQueryResponse(correlation!, nameof(CommandStatus.Completed), (int)CommandStatus.Completed,
                MessageId: MessageId) { TenantId = ProviderCatalogIdentity.PlatformTenantId, Domain = ProviderCatalogAggregate.Domain, EventCount = 0 });
        var reader = new EventStoreAgentCommandStatusReader(_ => _gateway);
        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations(statusReader: reader)
            .GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId, MessageId);
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AgentSetupWriteOutcome.UnableToVerify);
        await _gateway.Received(1).GetWorkloadCommandStatusAsync(ProviderCatalogIdentity.PlatformTenantId, MessageId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Missing_command_status_without_a_receipt_is_unverifiable()
    {
        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations()
            .GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId, "unknown-message");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(AgentSetupWriteOutcome.UnableToVerify);
    }

    [Theory]
    [InlineData(CommandStatus.PublishFailed, AgentSetupWriteOutcome.AwaitingProjection)]
    [InlineData(CommandStatus.TimedOut, AgentSetupWriteOutcome.Unavailable)]
    public async Task Stored_publish_failure_keeps_pending_truth_but_timeout_is_terminal(
        CommandStatus status, AgentSetupWriteOutcome expected)
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), "msg-outcome", Arg.Any<CancellationToken>())
            .Returns(new CommandStatusQueryResponse("corr", status.ToString(), (int)status,
                MessageId: "msg-outcome")
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Domain = ProviderCatalogAggregate.Domain,
            });

        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations()
            .GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId, "msg-outcome");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(expected);
    }

    [Fact]
    public async Task A_valid_submission_receipt_can_report_submitted_before_its_status_record_exists()
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CommandStatusQueryResponse?>(null));

        AgentOperationResult<ProviderCatalogCommandAcceptance> write = await Operations().CreateEntryAsync(CreateCommand());

        write.IsSuccess.ShouldBeTrue();
        write.Value.ShouldNotBeNull().TruthState.ShouldBe(AgentSetupTruthState.Submitted);
        (await Operations().GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId,
            write.Value.MessageId)).Value.ShouldBe(AgentSetupWriteOutcome.UnableToVerify);
    }

    [Fact]
    public async Task Failed_immediate_status_lookup_preserves_the_valid_receipt_identity()
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<CommandStatusQueryResponse?>(new InvalidOperationException("status unavailable")));

        AgentOperationResult<ProviderCatalogCommandAcceptance> write = await Operations().CreateEntryAsync(CreateCommand());

        write.IsSuccess.ShouldBeTrue();
        ProviderCatalogCommandAcceptance acceptance = write.Value.ShouldNotBeNull();
        SubmitCommandRequest submitted = _submitted.ShouldHaveSingleItem();
        acceptance.MessageId.ShouldBe(submitted.MessageId);
        acceptance.CorrelationId.ShouldBe(submitted.CorrelationId);
        acceptance.TruthState.ShouldBe(AgentSetupTruthState.Submitted);
    }

    [Theory]
    [InlineData("platform")]
    [InlineData("tenant")]
    public async Task Public_tenant_reads_remain_pending_when_a_committed_stream_is_ahead(string ahead)
    {
        SeedTenantDecisionView();
        TenantProviderCatalogInspectionResult current = (await Operations().ListTenantEntriesAsync(
            includeDisabled: true)).Value.ShouldNotBeNull();
        current.TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
        current.Entries.ShouldHaveSingleItem();

        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                long head = request.Domain == TenantProviderEnablementAggregate.Domain
                    ? ahead == "tenant" ? 2 : 1
                    : ahead == "platform" ? 2 : 1;
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, head, 0, false, null));
            });

        TenantProviderCatalogInspectionResult list = (await Operations().ListTenantEntriesAsync(
            includeDisabled: true)).Value.ShouldNotBeNull();
        TenantProviderCatalogInspectionResult detail = (await Operations().GetTenantEntryAsync(
            "openai", "gpt-4o")).Value.ShouldNotBeNull();

        list.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        detail.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        list.Freshness.ShouldBe(AgentSetupFreshness.Stale);
        detail.Freshness.ShouldBe(AgentSetupFreshness.Stale);
        list.Entries.ShouldBeEmpty();
        detail.Entries.ShouldBeEmpty();
        detail.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        list.ProjectedCommandMessageIds.ShouldBeNull();
        detail.ProjectedCommandMessageIds.ShouldBeNull();
    }

    [Fact]
    public async Task Rejected_create_with_projected_stream_but_no_row_is_authoritatively_absent()
    {
        string entryId = ProviderCatalogIdentity.EntryId("openai", "gpt-4o");
        _store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId),
            new ProviderCatalogReadModel
            {
                CatalogId = ProviderCatalogIdentity.PlatformTenantId,
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal) { [entryId] = 1 },
            });

        ProviderCatalogInspectionResult result = (await Operations().GetEntryAsync("openai", "gpt-4o"))
            .Value.ShouldNotBeNull();

        result.Status.ShouldBe(ProviderCatalogInspectionStatus.EntryNotFound);
        result.TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
        result.Freshness.ShouldBe(AgentSetupFreshness.Current);
        result.ProjectedCommandMessageIds.ShouldBeNull();

        ProviderCatalogInspectionResult waiting = (await Operations().GetEntryAsync("openai", "gpt-4o",
            expectedCapabilityVersion: 1)).Value.ShouldNotBeNull();
        waiting.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        waiting.Freshness.ShouldBe(AgentSetupFreshness.Stale);
    }

    [Theory]
    [InlineData("missing-stream", AgentSetupTruthState.ProjectionConfirmed)]
    [InlineData("other", AgentSetupTruthState.AuthoritativePending)]
    public async Task Named_missing_stream_is_current_only_for_exact_gateway_absence(
        string reason, AgentSetupTruthState expected)
    {
        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<StreamReadPage>>(_ => throw new EventStoreGatewayException(404, "Not Found", reasonCode: reason));

        ProviderCatalogInspectionResult result = (await Operations().GetEntryAsync("openai", "gpt-4o")).Value.ShouldNotBeNull();

        result.Status.ShouldBe(reason == "missing-stream"
            ? ProviderCatalogInspectionStatus.EntryNotFound : ProviderCatalogInspectionStatus.Success);
        result.TruthState.ShouldBe(expected);
    }

    [Fact]
    public async Task Completed_platform_no_op_confirms_the_submitted_message_without_a_new_projection()
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new CommandStatusQueryResponse(_submitted.Single(item => item.MessageId == call.ArgAt<string>(1)).CorrelationId!, nameof(CommandStatus.Completed),
                (int)CommandStatus.Completed, MessageId: call.ArgAt<string>(1))
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Domain = ProviderCatalogAggregate.Domain,
                EventCount = 0,
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull().TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
        result.Value.MessageId.ShouldBe(_submitted.ShouldHaveSingleItem().MessageId);
    }

    [Theory]
    [InlineData("Applied", AgentSetupTruthState.AuthoritativePending)]
    [InlineData("AlreadyApplied", AgentSetupTruthState.ProjectionConfirmed)]
    public async Task Governance_receipt_effect_controls_the_exact_submitted_write_truth(
        string effect, AgentSetupTruthState expectedTruth)
    {
        _gateway.SubmitCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                SubmitCommandRequest request = call.Arg<SubmitCommandRequest>();
                _submitted.Add(request);
                using JsonDocument payload = JsonDocument.Parse($$"""{"effect":"{{effect}}"}""");
                return new SubmitCommandResponse(request.CorrelationId!, payload.RootElement.Clone(), request.MessageId);
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull().TruthState.ShouldBe(expectedTruth);
        result.Value.MessageId.ShouldBe(_submitted.ShouldHaveSingleItem().MessageId);
        await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
    }

    [Fact]
    public async Task Non_string_governance_receipt_effect_is_unverifiable_without_throwing()
    {
        _gateway.SubmitCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                SubmitCommandRequest request = call.Arg<SubmitCommandRequest>();
                using JsonDocument payload = JsonDocument.Parse("""{"effect":42}""");
                return new SubmitCommandResponse(request.CorrelationId!, payload.RootElement.Clone(), request.MessageId);
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.UnableToVerify);
        await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
    }

    [Fact]
    public async Task Operator_list_without_expected_version_remains_pending_when_known_heads_match()
    {
        SeedProjectedEntry(1);

        ProviderCatalogInspectionResult result = (await Operations().ListEntriesAsync(includeDisabled: true))
            .Value.ShouldNotBeNull();

        result.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        result.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        result.Freshness.ShouldBe(AgentSetupFreshness.Stale);
    }

    [Fact]
    public async Task Rejected_platform_command_is_terminal_even_if_another_writer_advances_the_projection()
    {
        SeedProjectedEntry(2);
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new CommandStatusQueryResponse(_submitted.Single(item => item.MessageId == call.ArgAt<string>(1)).CorrelationId!, nameof(CommandStatus.Rejected),
                (int)CommandStatus.Rejected, "InvalidProviderModelMetadataRejection", call.ArgAt<string>(1))
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Domain = ProviderCatalogAggregate.Domain,
                EventCount = null,
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Rejected);
        _submitted.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("infrastructure", AgentSetupWriteOutcome.Unavailable)]
    [InlineData("unknown-rejection", AgentSetupWriteOutcome.UnableToVerify)]
    [InlineData("retryable", AgentSetupWriteOutcome.Submitted)]
    [InlineData("mismatched-status", AgentSetupWriteOutcome.UnableToVerify)]
    public async Task Only_canonical_domain_rejections_are_reported_as_rejected(
        string scenario, AgentSetupWriteOutcome expected)
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), "msg-outcome", Arg.Any<CancellationToken>())
            .Returns(new CommandStatusQueryResponse("corr",
                scenario == "mismatched-status" ? nameof(CommandStatus.Completed) : nameof(CommandStatus.Rejected),
                (int)CommandStatus.Rejected, MessageId: "msg-outcome")
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Domain = ProviderCatalogAggregate.Domain,
                FailureReason = scenario == "infrastructure" ? "ConcurrencyConflict" : null,
                Retryable = scenario == "retryable",
            });

        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations()
            .GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId, "msg-outcome");

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(expected);
        result.Value.ShouldNotBe(AgentSetupWriteOutcome.Rejected);
    }

    [Fact]
    public async Task Completed_tenant_no_op_and_cross_tenant_status_are_scoped_to_the_command_target()
    {
        SeedProjectedEntry(1);
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new CommandStatusQueryResponse(_submitted.Single(item => item.MessageId == call.ArgAt<string>(1)).CorrelationId!, nameof(CommandStatus.Completed),
                (int)CommandStatus.Completed, MessageId: call.ArgAt<string>(1))
            {
                TenantId = TenantId,
                Domain = TenantProviderEnablementAggregate.Domain,
                EventCount = 0,
            });

        var command = new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0,
            SelectableEntry(1).DataHandling);
        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().SetTenantEnablementAsync(command);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldNotBeNull().TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
        AgentOperationResult<AgentSetupWriteOutcome> otherTenant = await Operations()
            .GetCommandWriteOutcomeAsync("another-tenant", result.Value.MessageId);

        // Story 5.4 AC4: a foreign status is indistinguishable from an absent one and discloses nothing.
        otherTenant.IsSuccess.ShouldBeTrue();
        otherTenant.Value.ShouldBe(AgentSetupWriteOutcome.UnableToVerify);
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((CommandStatusQueryResponse?)null);
        AgentOperationResult<AgentSetupWriteOutcome> absent = await Operations()
            .GetCommandWriteOutcomeAsync("another-tenant", "absent-message");
        absent.IsSuccess.ShouldBe(otherTenant.IsSuccess);
        absent.Value.ShouldBe(otherTenant.Value);
    }

    [Fact]
    public async Task Platform_enablement_read_reports_disabled_state_and_denies_tenant_admin_before_lookup()
    {
        SeedProjectedEntry(1);
        var tenant = new TenantProviderEnablementReadModel { ProjectionVersion = "2", LastSequenceNumber = 2 };
        tenant.State.Apply(new TenantProviderModelEnablementSet(TenantId, "openai", "gpt-4o", false, 2,
            "operator", null));
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), tenant);

        TenantProviderEnablementInspectionResult visible = (await Operations()
            .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();
        visible.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        visible.Enabled.ShouldBe(false);
        visible.Revision.ShouldBe(2);

        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "tenant-admin", IsAgentsAdmin: true));
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());
        int priorGets = _store.GetCount;
        TenantProviderEnablementInspectionResult denied = (await Operations()
            .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();
        denied.Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
        denied.Enabled.ShouldBeNull();
        _store.GetCount.ShouldBe(priorGets);
    }

    [Theory]
    [InlineData("platform-list", "other-tenant", "other-tenant")]
    [InlineData("platform-detail", "system", "other-catalog")]
    [InlineData("tenant-list", "other-tenant", "system")]
    [InlineData("tenant-detail", "", "")]
    [InlineData("enablement-read", "other-tenant", "other-tenant")]
    [InlineData("enablement-write", "other-tenant", "other-tenant")]
    public async Task Misrouted_platform_projection_cannot_render_or_supply_tenant_enablement_terms(
        string operation, string modelTenant, string modelCatalog)
    {
        SeedProjectedEntry(1);
        string key = ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId);
        ProviderCatalogReadModel platform = _store.Snapshot<ProviderCatalogReadModel>(StoreName, key).ShouldNotBeNull();
        platform.TenantId = modelTenant;
        platform.CatalogId = modelCatalog;
        platform.ProjectionVersion = "foreign-projection";
        platform.StreamCommandMessageIds[ProviderCatalogIdentity.EntryId("openai", "gpt-4o")] = ["foreign-command"];
        _store.Seed(StoreName, key, platform);
        var tenant = new TenantProviderEnablementReadModel { ProjectionVersion = "2", LastSequenceNumber = 2 };
        tenant.State.Apply(new TenantProviderModelEnablementSet(TenantId, "openai", "gpt-4o", true, 2, "operator", null));
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), tenant);
        IProviderCatalogOperations operations = Operations();

        if (operation is "platform-list" or "platform-detail")
        {
            AgentOperationResult<ProviderCatalogInspectionResult> result = operation == "platform-list"
                ? await operations.ListEntriesAsync(includeDisabled: false)
                : await operations.GetEntryAsync("openai", "gpt-4o");
            JsonSerializer.Serialize(result.Value.ShouldNotBeNull()).ShouldBe(
                JsonSerializer.Serialize(ProviderCatalogInspectionResult.Unavailable()));
        }
        else if (operation is "tenant-list" or "tenant-detail")
        {
            AgentOperationResult<TenantProviderCatalogInspectionResult> result = operation == "tenant-list"
                ? await operations.ListTenantEntriesAsync()
                : await operations.GetTenantEntryAsync("openai", "gpt-4o");
            JsonSerializer.Serialize(result.Value.ShouldNotBeNull()).ShouldBe(JsonSerializer.Serialize(
                new TenantProviderCatalogInspectionResult(ProviderCatalogInspectionStatus.Unavailable, [])));
        }
        else if (operation == "enablement-read")
        {
            TenantProviderEnablementInspectionResult enablement = (await operations
                .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();
            enablement.ShouldBe(new TenantProviderEnablementInspectionResult(ProviderCatalogInspectionStatus.Unavailable, null, null));
        }
        else
        {
            AgentOperationResult<ProviderCatalogCommandAcceptance> write = await operations.SetTenantEnablementAsync(
                new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 2, null));
            write.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Unavailable);
            write.Value.ShouldBeNull();
        }

        _store.GetCount.ShouldBe(operation == "enablement-read" ? 2 : 1);
        _gateway.ReceivedCalls().ShouldBeEmpty();
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tenant_disable_dispatches_even_when_platform_terms_are_absent()
    {
        SeedProjectedEntry(1);
        ProviderCatalogReadModel platform = _store.Snapshot<ProviderCatalogReadModel>(StoreName,
            ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId)).ShouldNotBeNull();
        platform.Entries[0] = platform.Entries[0] with { DataHandling = null };
        _store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId), platform);
        var command = new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", false, 0, null);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().SetTenantEnablementAsync(command);

        result.IsSuccess.ShouldBeTrue();
        SubmitCommandRequest sent = _submitted.ShouldHaveSingleItem();
        sent.Tenant.ShouldBe(TenantId);
        sent.CommandType.ShouldBe(nameof(SetTenantProviderModelEnablement));
        JsonSerializer.Deserialize<SetTenantProviderModelEnablement>(sent.Payload.GetRawText()).ShouldNotBeNull()
            .CurrentTerms.ShouldBeNull();
    }

    [Fact]
    public async Task Tenant_disable_dispatches_during_platform_store_failure()
    {
        IReadModelStore failedStore = Substitute.For<IReadModelStore>();
        failedStore.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ReadModelEntry<ProviderCatalogReadModel>>(new InvalidOperationException("offline")));
        var command = new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", false, 2, null);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations(failedStore)
            .SetTenantEnablementAsync(command);

        result.IsSuccess.ShouldBeTrue();
        _submitted.ShouldHaveSingleItem().CommandType.ShouldBe(nameof(SetTenantProviderModelEnablement));
        await failedStore.DidNotReceive().GetAsync<ProviderCatalogReadModel>(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("", "gpt-4o")]
    [InlineData("openai", " ")]
    public async Task Blank_enablement_identifier_returns_validation_failure_before_lookup(
        string providerId, string modelId)
    {
        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations()
            .SetTenantEnablementAsync(new SetTenantProviderModelEnablement(TenantId,
                providerId, modelId, true, 0, null));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        _store.GetCount.ShouldBe(0);
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tenant_enablement_distinguishes_a_missing_model_from_an_unavailable_store()
    {
        var command = new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0, null);
        AgentOperationResult<ProviderCatalogCommandAcceptance> missing = await Operations().SetTenantEnablementAsync(command);
        missing.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotFound);

        IReadModelStore failedStore = Substitute.For<IReadModelStore>();
        failedStore.GetAsync<ProviderCatalogReadModel>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ReadModelEntry<ProviderCatalogReadModel>>(new InvalidOperationException("store offline")));

        AgentOperationResult<ProviderCatalogCommandAcceptance> unavailable = await Operations(failedStore)
            .SetTenantEnablementAsync(command);
        unavailable.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Unavailable);
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tenant_enablement_waits_for_a_committed_platform_create_awaiting_projection()
    {
        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, 1, 0, false, null));
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().SetTenantEnablementAsync(
            new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0, null));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Unavailable);
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Operator_reads_and_enablement_inspection_wait_for_authoritative_stream_heads()
    {
        SeedProjectedEntry(1);
        var tenant = new TenantProviderEnablementReadModel { LastSequenceNumber = 1 };
        tenant.State.Apply(new TenantProviderModelEnablementSet(TenantId, "openai", "gpt-4o", true, 1,
            "operator", null));
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), tenant);
        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, 2, 0, false, null));
            });

        ProviderCatalogInspectionResult list = (await Operations().ListEntriesAsync(true)).Value.ShouldNotBeNull();
        ProviderCatalogInspectionResult detail = (await Operations().GetEntryAsync("openai", "gpt-4o")).Value.ShouldNotBeNull();
        foreach (ProviderCatalogInspectionResult result in new[] { list, detail })
        {
            result.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
            result.Entries.ShouldBeEmpty();
            result.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        }

        TenantProviderEnablementInspectionResult enablement = (await Operations()
            .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();
        enablement.Enabled.ShouldBeNull();
        enablement.Revision.ShouldBeNull();
        enablement.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
    }

    [Fact]
    public async Task Operator_enablement_inspection_waits_for_lagging_platform_terms_even_with_current_tenant_state()
    {
        SeedProjectedEntry(1);
        var tenant = new TenantProviderEnablementReadModel { LastSequenceNumber = 1 };
        tenant.State.Apply(new TenantProviderModelEnablementSet(TenantId, "openai", "gpt-4o", true, 1,
            "operator", null));
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), tenant);
        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                long latest = request.Domain == ProviderCatalogAggregate.Domain ? 2 : 1;
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, latest, 0, false, null));
            });

        TenantProviderEnablementInspectionResult result = (await Operations()
            .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();

        result.Enabled.ShouldBeNull();
        result.Revision.ShouldBeNull();
        result.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
    }

    [Fact]
    public async Task Public_tenant_enablement_rejects_migration_provenance_before_lookup_or_dispatch()
    {
        var command = new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0, null,
            MigratedFrom: "legacy:forged");

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().SetTenantEnablementAsync(command);

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Blocked);
        _store.GetCount.ShouldBe(0);
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Authorized_decision_dispatches_exact_current_terms_with_tenant_actor_and_trusted_decision_time()
    {
        SeedTenantDecisionView();
        DateTimeOffset before = DateTimeOffset.UtcNow;
        ProviderDataHandlingRecord terms = SelectableEntry(1).DataHandling.ShouldNotBeNull();
        var decision = new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1, terms, default);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().DecideDataHandlingAsync(decision);

        DateTimeOffset after = DateTimeOffset.UtcNow;
        result.IsSuccess.ShouldBeTrue();
        SubmitCommandRequest sent = _submitted.ShouldHaveSingleItem();
        sent.Tenant.ShouldBe(TenantId);
        sent.AggregateId.ShouldBe(TenantId);
        sent.CommandType.ShouldBe(nameof(DecideProviderDataHandling));
        sent.Extensions.ShouldNotBeNull()["actor:tenantAgentAdministrator"].ShouldBe("true");
        DecideProviderDataHandling payload = JsonSerializer.Deserialize<DecideProviderDataHandling>(sent.Payload.GetRawText()).ShouldNotBeNull();
        ProviderDataHandlingPolicy.SameSnapshot(payload.ConfirmedTerms, terms).ShouldBeTrue();
        payload.DecidedAt.ShouldBeGreaterThanOrEqualTo(before);
        payload.DecidedAt.ShouldBeLessThanOrEqualTo(after);
    }

    [Theory]
    [InlineData("effective-at")]
    [InlineData("declaration")]
    [InlineData("null-regions")]
    public async Task Decision_rejects_an_altered_or_malformed_submitted_terms_snapshot(string change)
    {
        SeedTenantDecisionView();
        ProviderDataHandlingRecord terms = SelectableEntry(1).DataHandling.ShouldNotBeNull();
        ProviderDataHandlingRecord submitted = change switch
        {
            "effective-at" => terms with { EffectiveAt = DateTimeOffset.UtcNow },
            "declaration" => terms with
            {
                TighteningDeclaration = new ProviderDataHandlingTighteningDeclaration(
                0, 1, new ProviderDataHandlingFieldDiff(40, 30, false, false, [], [], "old", "terms-v1"),
                "operator", "PlatformOperator", DateTimeOffset.UtcNow)
            },
            _ => terms with { ProcessingRegions = null! },
        };
        var decision = new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1, submitted, default);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().DecideDataHandlingAsync(decision);

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Stale);
        await _gateway.DidNotReceiveWithAnyArgs().SubmitCommandAsync(default!, default);
    }

    [Fact]
    public async Task Retained_key_sends_original_terms_for_authoritative_reconciliation_after_platform_terms_advance()
    {
        SeedTenantDecisionView();
        ProviderDataHandlingRecord original = SelectableEntry(1).DataHandling.ShouldNotBeNull();
        ProviderCatalogReadModel platform = _store.Snapshot<ProviderCatalogReadModel>(StoreName,
            ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId)).ShouldNotBeNull();
        platform.Entries[0] = platform.Entries[0] with
        {
            DataHandling = original with { DataHandlingVersion = 2, TermsReferenceId = "terms-v2" },
        };
        _store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId), platform);
        var decision = new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1, original, default);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().DecideDataHandlingAsync(
            decision, new AgentOperationOptions(CorrelationId, MessageId));

        result.IsSuccess.ShouldBeTrue();
        SubmitCommandRequest sent = _submitted.ShouldHaveSingleItem();
        sent.MessageId.ShouldBe(MessageId);
        sent.IdempotencyKey.ShouldBe(MessageId);
        JsonSerializer.Deserialize<DecideProviderDataHandling>(sent.Payload.GetRawText()).ShouldNotBeNull()
            .ConfirmedTerms.DataHandlingVersion.ShouldBe(1);
    }

    [Fact]
    public async Task An_accepted_create_answers_with_a_structured_identity_and_the_submitted_stage()
    {
        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.IsSuccess.ShouldBeTrue();
        ProviderCatalogCommandAcceptance acceptance = result.Value.ShouldNotBeNull();
        acceptance.ProviderId.ShouldBe("openai");
        acceptance.ModelId.ShouldBe("gpt-4o");
        acceptance.MessageId.ShouldNotBeNullOrWhiteSpace();
        acceptance.CorrelationId.ShouldNotBeNullOrWhiteSpace();
        acceptance.TruthState.ShouldBe(AgentSetupTruthState.Submitted);
    }

    [Theory]
    [InlineData("provenance")]
    [InlineData("historical-version")]
    public async Task Public_create_rejects_migration_only_fields(string kind)
    {
        CreateProviderModelEntry command = kind == "provenance"
            ? CreateCommand() with { MigratedFrom = string.Empty }
            : CreateCommand() with { InitialCapabilityVersion = 2 };

        IAgentCommandStatusReader reader = Substitute.For<IAgentCommandStatusReader>();
        IAgentCommandIdentityFactory identities = Substitute.For<IAgentCommandIdentityFactory>();
        IProviderCatalogOperations operations = Operations(identityFactory: identities, statusReader: reader);

        AgentOperationResult<ProviderCatalogCommandAcceptance> invalidCorrelation =
            await operations.CreateEntryAsync(command, new AgentOperationOptions("malformed", MessageId));
        AgentOperationResult<ProviderCatalogCommandAcceptance> invalidKey =
            await operations.CreateEntryAsync(command, new AgentOperationOptions(CorrelationId, ""));
        AgentOperationResult<ProviderCatalogCommandAcceptance> omitted = await operations.CreateEntryAsync(command);
        AgentOperationResult<ProviderCatalogCommandAcceptance> canonical =
            await operations.CreateEntryAsync(command, new AgentOperationOptions(CorrelationId, MessageId));

        invalidCorrelation.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        invalidCorrelation.CorrelationId.ShouldBeNull();
        invalidKey.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.ValidationFailed);
        invalidKey.CorrelationId.ShouldBe(CorrelationId);
        omitted.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Blocked);
        canonical.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Blocked);
        reader.ReceivedCalls().ShouldBeEmpty();
        identities.ReceivedCalls().ShouldBeEmpty();
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Unauthorized_create_is_denied_before_migration_field_validation()
    {
        _contextProvider.GetContext().Returns(AgentAdministrationContext.Anonymous);
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());
        CreateProviderModelEntry command = CreateCommand() with { MigratedFrom = "legacy:forged" };
        IAgentCommandStatusReader reader = Substitute.For<IAgentCommandStatusReader>();
        IProviderCatalogOperations operations = Operations(statusReader: reader);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result =
            await operations.CreateEntryAsync(command, new AgentOperationOptions("malformed", ""));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotAuthorized);
        result.CorrelationId.ShouldBeNull();
        reader.ReceivedCalls().ShouldBeEmpty();
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_acceptance_carries_no_eventstore_or_secret_internals()
    {
        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        string serialized = JsonSerializer.Serialize(result.Value);
        serialized.ShouldNotContain("revision", Case.Insensitive);
        serialized.ShouldNotContain("stream", Case.Insensitive);
        serialized.ShouldNotContain("aggregate", Case.Insensitive);
        serialized.ShouldNotContain("cfg-openai-gpt4o");
        serialized.ShouldNotContain("sk-");
    }

    [Fact]
    public async Task A_write_then_projection_then_read_reaches_projection_confirmed()
    {
        _ = await Operations().CreateEntryAsync(CreateCommand());

        ProviderCatalogInspectionResult before = (await Operations().GetEntryAsync("openai", "gpt-4o", expectedCapabilityVersion: 1))
            .Value
            .ShouldNotBeNull();
        before.Status.ShouldBe(ProviderCatalogInspectionStatus.EntryNotFound);
        before.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        before.Freshness.ShouldBe(AgentSetupFreshness.Stale);
        before.Entries.ShouldBeEmpty();

        SeedProjectedEntry(capabilityVersion: 1);

        ProviderCatalogInspectionResult after = (await Operations().GetEntryAsync("openai", "gpt-4o", expectedCapabilityVersion: 1))
            .Value
            .ShouldNotBeNull();
        after.TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
        after.Entries.ShouldHaveSingleItem().Pricing.ShouldNotBeNull().Currency.ShouldBe("USD");
        after.Entries[0].IsSelectableForNewActiveUse.ShouldBeTrue();
    }

    [Fact]
    public async Task A_read_that_outruns_the_projection_is_authoritative_pending()
    {
        SeedProjectedEntry(capabilityVersion: 1);

        ProviderCatalogInspectionResult result = (await Operations().GetEntryAsync("openai", "gpt-4o", expectedCapabilityVersion: 2))
            .Value
            .ShouldNotBeNull();

        result.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        result.Freshness.ShouldBe(AgentSetupFreshness.Stale);
        result.Entries.ShouldHaveSingleItem().CapabilityVersion.ShouldBe(1);
    }

    [Fact]
    public async Task A_list_waiting_on_a_newer_projection_version_is_authoritative_pending()
    {
        SeedProjectedEntry(capabilityVersion: 1);

        ProviderCatalogInspectionResult result = (await Operations().ListEntriesAsync(includeDisabled: true, expectedProjectionVersion: "9"))
            .Value
            .ShouldNotBeNull();

        result.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        result.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        result.Freshness.ShouldBe(AgentSetupFreshness.Stale);
        result.Entries.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task An_unparseable_expected_projection_version_is_treated_as_behind()
    {
        SeedProjectedEntry(capabilityVersion: 1);

        ProviderCatalogInspectionResult result = (await Operations().ListEntriesAsync(includeDisabled: true, expectedProjectionVersion: "not-a-number"))
            .Value
            .ShouldNotBeNull();

        result.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        result.Freshness.ShouldBe(AgentSetupFreshness.Stale);
    }

    [Fact]
    public async Task An_unauthorized_write_does_not_dispatch()
    {
        _contextProvider.GetContext().Returns(AgentAdministrationContext.Anonymous);
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotAuthorized);
        await _gateway.DidNotReceiveWithAnyArgs().SubmitCommandAsync(default!, default);
    }

    [Fact]
    public async Task Select_provider_model_stays_out_of_scope_on_the_administration_surface()
    {
        IAgentAdministrationOperations administration = new EventStoreAgentAdministrationOperations(
            _contextProvider,
            new AgentAdministrationOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            new AgentResponseModeOrchestrator(new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            new AgentActivationProviderRevalidation(
                Substitute.For<IProviderCatalogReader>(),
                Substitute.For<IApproverPolicyResolver>(),
                new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission())),
            _store,
            Options.Create(new AgentSetupReadModelOptions { StateStoreName = StoreName }),
            new AgentCommandIdentityFactory(),
            new DeferredAgentCommandStatusReader());

        AgentOperationResult result = await administration.SelectProviderModelAsync(
            new Hexalith.Agents.Contracts.Agent.Commands.SelectAgentProviderModel("openai", "gpt-4o", 1));

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Unavailable);
    }

    [Theory]
    [InlineData("list")]
    [InlineData("get")]
    public async Task Tenant_administrator_cannot_read_the_platform_catalog(string read)
    {
        SeedProjectedEntry(1);
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "tenant-admin", IsAgentsAdmin: true));
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());
        int priorGets = _store.GetCount;

        ProviderCatalogInspectionResult result = (read == "list"
            ? await Operations().ListEntriesAsync(includeDisabled: true)
            : await Operations().GetEntryAsync("openai", "gpt-4o")).Value.ShouldNotBeNull();

        result.Status.ShouldBe(ProviderCatalogInspectionStatus.NotAuthorized);
        result.Entries.ShouldBeEmpty();
        _store.GetCount.ShouldBe(priorGets);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    [InlineData("enable")]
    [InlineData("disable")]
    [InlineData("tenant-enable")]
    public async Task Tenant_administrator_cannot_mutate_platform_catalog_or_tenant_enablement(string write)
    {
        SeedProjectedEntry(1);
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "tenant-admin", IsAgentsAdmin: true));
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());
        IProviderCatalogOperations operations = Operations();

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = write switch
        {
            "create" => await operations.CreateEntryAsync(CreateCommand()),
            "update" => await operations.UpdateEntryAsync(UpdateCommand()),
            "enable" => await operations.EnableEntryAsync(new EnableProviderModelEntry("openai", "gpt-4o", 0)),
            "disable" => await operations.DisableEntryAsync(new DisableProviderModelEntry("openai", "gpt-4o", 0)),
            _ => await operations.SetTenantEnablementAsync(new SetTenantProviderModelEnablement(TenantId,
                "openai", "gpt-4o", true, 0, null)),
        };

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotAuthorized);
        _submitted.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ProviderCatalogIdentity.PlatformTenantId)]
    [InlineData("another-tenant")]
    public async Task Tenant_administrator_cannot_read_platform_or_other_tenant_command_outcomes(string targetTenantId)
    {
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "tenant-admin", IsAgentsAdmin: true));
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());

        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations()
            .GetCommandWriteOutcomeAsync(targetTenantId, "msg-outcome");

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotAuthorized);
        await _gateway.DidNotReceiveWithAnyArgs().GetWorkloadCommandStatusAsync(default!, default!, default);
    }

    [Fact]
    public async Task Platform_operator_without_tenant_administration_cannot_decide_terms()
    {
        SeedTenantDecisionView();
        _contextProvider.GetContext().Returns(new AgentAdministrationContext(TenantId, "operator", IsAgentsAdmin: false,
            IsPlatformOperator: true));
        _contextProvider.GetContextAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(_ => _contextProvider.GetContext());
        ProviderDataHandlingRecord terms = SelectableEntry(1).DataHandling.ShouldNotBeNull();

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().DecideDataHandlingAsync(
            new DecideProviderDataHandling("openai", "gpt-4o", 1, true, "approved", 1, terms, default));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotAuthorized);
        _submitted.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("create")]
    [InlineData("update")]
    public async Task Create_and_update_stamp_terms_effective_time_from_the_trusted_clock(string write)
    {
        DateTimeOffset trusted = new(2026, 9, 26, 8, 30, 0, TimeSpan.Zero);
        DateTimeOffset forged = trusted.AddDays(-10);
        IProviderCatalogOperations operations = Operations(clock: new FixedClock(trusted));

        _ = write == "create"
            ? await operations.CreateEntryAsync(CreateCommand() with
            {
                DataHandling = CreateCommand().DataHandling! with { EffectiveAt = forged },
            })
            : await operations.UpdateEntryAsync(UpdateCommand() with
            {
                DataHandling = UpdateCommand().DataHandling! with { EffectiveAt = forged },
            });

        string raw = _submitted.ShouldHaveSingleItem().Payload.GetRawText();
        ProviderDataHandlingRecord? sent = write == "create"
            ? JsonSerializer.Deserialize<CreateProviderModelEntry>(raw).ShouldNotBeNull().DataHandling
            : JsonSerializer.Deserialize<UpdateProviderModelEntry>(raw).ShouldNotBeNull().DataHandling;
        sent.ShouldNotBeNull().EffectiveAt.ShouldBe(trusted);
    }

    [Theory]
    [InlineData(1, AgentSetupWriteOutcome.AwaitingProjection)]
    [InlineData(null, AgentSetupWriteOutcome.UnableToVerify)]
    public async Task Completed_command_outcome_depends_on_its_event_count(int? eventCount, AgentSetupWriteOutcome expected)
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), "msg-outcome", Arg.Any<CancellationToken>())
            .Returns(new CommandStatusQueryResponse("corr", nameof(CommandStatus.Completed), (int)CommandStatus.Completed,
                MessageId: "msg-outcome")
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Domain = ProviderCatalogAggregate.Domain,
                EventCount = eventCount,
            });

        AgentOperationResult<AgentSetupWriteOutcome> result = await Operations()
            .GetCommandWriteOutcomeAsync(ProviderCatalogIdentity.PlatformTenantId, "msg-outcome");

        result.Value.ShouldBe(expected);
    }

    [Fact]
    public async Task Committed_platform_write_with_events_is_authoritatively_pending()
    {
        _gateway.GetWorkloadCommandStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => new CommandStatusQueryResponse(_submitted.Single(item => item.MessageId == call.ArgAt<string>(1)).CorrelationId!, nameof(CommandStatus.Completed),
                (int)CommandStatus.Completed, MessageId: call.ArgAt<string>(1))
            {
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Domain = ProviderCatalogAggregate.Domain,
                EventCount = 1,
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().CreateEntryAsync(CreateCommand());

        result.Value.ShouldNotBeNull().TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
    }

    [Fact]
    public async Task Tenant_enablement_reports_a_rejected_platform_create_as_not_found()
    {
        string entryId = ProviderCatalogIdentity.EntryId("openai", "gpt-4o");
        _store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId),
            new ProviderCatalogReadModel
            {
                CatalogId = ProviderCatalogIdentity.PlatformTenantId,
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal) { [entryId] = 1 },
            });

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().SetTenantEnablementAsync(
            new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0, null));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.NotFound);
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tenant_enablement_for_a_platform_disabled_entry_is_blocked_before_dispatch()
    {
        SeedProjectedEntry(1);
        ProviderCatalogReadModel platform = _store.Snapshot<ProviderCatalogReadModel>(StoreName,
            ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId)).ShouldNotBeNull();
        platform.Entries[0] = platform.Entries[0] with { Status = ProviderModelStatus.Disabled };
        _store.Seed(StoreName, ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId), platform);

        AgentOperationResult<ProviderCatalogCommandAcceptance> result = await Operations().SetTenantEnablementAsync(
            new SetTenantProviderModelEnablement(TenantId, "openai", "gpt-4o", true, 0, null));

        result.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Blocked);
        _submitted.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tenant_without_an_enablement_stream_has_a_confirmed_empty_catalog()
    {
        SeedProjectedEntry(1);
        _gateway.ReadStreamAsync(Arg.Is<StreamReadRequest>(request => request.Domain == TenantProviderEnablementAggregate.Domain),
                Arg.Any<CancellationToken>())
            .Returns<Task<StreamReadPage>>(_ => throw new EventStoreGatewayException(404, "Not Found",
                reasonCode: StreamReplayReasonCodes.MissingStream));

        TenantProviderCatalogInspectionResult list = (await Operations().ListTenantEntriesAsync(includeDisabled: true))
            .Value.ShouldNotBeNull();
        TenantProviderCatalogInspectionResult detail = (await Operations().GetTenantEntryAsync("openai", "gpt-4o"))
            .Value.ShouldNotBeNull();

        list.Status.ShouldBe(ProviderCatalogInspectionStatus.Success);
        list.Entries.ShouldBeEmpty();
        list.TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
        detail.Status.ShouldBe(ProviderCatalogInspectionStatus.EntryNotFound);
        detail.TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);
    }

    [Fact]
    public async Task Tenant_with_an_unprojected_enablement_stream_stays_pending()
    {
        SeedProjectedEntry(1);

        TenantProviderCatalogInspectionResult list = (await Operations().ListTenantEntriesAsync(includeDisabled: true))
            .Value.ShouldNotBeNull();
        list.TruthState.ShouldBe(AgentSetupTruthState.ProjectionConfirmed);

        _gateway.ReadStreamAsync(Arg.Is<StreamReadRequest>(request => request.Domain == TenantProviderEnablementAggregate.Domain),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, 1, 0, false, null));
            });

        TenantProviderCatalogInspectionResult pending = (await Operations().ListTenantEntriesAsync(includeDisabled: true))
            .Value.ShouldNotBeNull();
        pending.TruthState.ShouldBe(AgentSetupTruthState.AuthoritativePending);
        pending.Entries.ShouldBeEmpty();
    }

    private IProviderCatalogOperations Operations(IReadModelStore? store = null, TimeProvider? clock = null,
        IAgentCommandIdentityFactory? identityFactory = null, IAgentCommandStatusReader? statusReader = null)
    {
        var dispatcher = new EventStoreAgentCommandDispatcher(_gateway, new FixtureTrustedCommandAdmission());
        return new EventStoreProviderCatalogOperations(
            _contextProvider,
            new ProviderCatalogAdministrationOrchestrator(dispatcher),
            store ?? _store,
            Options.Create(new ProviderCatalogReadModelOptions { StateStoreName = StoreName }),
            identityFactory ?? new AgentCommandIdentityFactory(), clock, _gateway, statusReader ?? new CapableProviderCommandStatusReader(_gateway));
    }

    private void SeedProjectedEntry(int capabilityVersion)
        => _store.Seed(
            StoreName,
            ProviderCatalogReadModelAddresses.Detail(ProviderCatalogIdentity.PlatformTenantId),
            new ProviderCatalogReadModel
            {
                CatalogId = ProviderCatalogIdentity.PlatformTenantId,
                TenantId = ProviderCatalogIdentity.PlatformTenantId,
                Entries = [SelectableEntry(capabilityVersion)],
                LastSequenceNumber = capabilityVersion,
                StreamSequences = new Dictionary<string, long>(StringComparer.Ordinal)
                {
                    [ProviderCatalogIdentity.EntryId("openai", "gpt-4o")] = 1,
                },
                ProjectedAt = new DateTimeOffset(2026, 6, 24, 12, 0, 0, TimeSpan.Zero),
                ProjectionVersion = capabilityVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });

    [Fact]
    public async Task A_misrouted_tenant_enablement_model_renders_nothing_on_tenant_or_platform_reads()
    {
        SeedProjectedEntry(1);
        var foreign = new TenantProviderEnablementReadModel { LastSequenceNumber = 1 };
        foreign.State.Apply(new TenantProviderModelEnablementSet("other-tenant", "openai", "gpt-4o", true, 1,
            "operator", null));
        foreign.ProjectedCommandMessageIds.Add("foreign-command");
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), foreign);

        TenantProviderCatalogInspectionResult list = (await Operations().ListTenantEntriesAsync(includeDisabled: true))
            .Value.ShouldNotBeNull();
        TenantProviderCatalogInspectionResult detail = (await Operations().GetTenantEntryAsync("openai", "gpt-4o"))
            .Value.ShouldNotBeNull();
        TenantProviderEnablementInspectionResult platform = (await Operations()
            .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();

        list.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        list.Entries.ShouldBeEmpty();
        list.ProjectedCommandMessageIds.ShouldBeNull();
        detail.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        detail.Entries.ShouldBeEmpty();
        platform.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        platform.Enabled.ShouldBeNull();
        platform.Revision.ShouldBeNull();
        platform.ProjectedCommandMessageIds.ShouldBeNull();
        await _gateway.DidNotReceive().ReadStreamAsync(Arg.Is<StreamReadRequest>(request =>
            request.Domain == TenantProviderEnablementAggregate.Domain), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(-1L)]
    public async Task UnscopedEmptyTenantEnablementModelWithNonZeroSequenceReturnsUnavailableOnTenantAndPlatformReads(
        long lastSequenceNumber)
    {
        SeedProjectedEntry(1);
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId),
            new TenantProviderEnablementReadModel { LastSequenceNumber = lastSequenceNumber });
        _gateway.ReadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                StreamReadRequest request = call.Arg<StreamReadRequest>();
                return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                    new StreamReadMetadata(request.FromSequence, null, null, lastSequenceNumber, 0, false, null));
            });

        TenantProviderCatalogInspectionResult list = (await Operations().ListTenantEntriesAsync(includeDisabled: true))
            .Value.ShouldNotBeNull();
        TenantProviderCatalogInspectionResult detail = (await Operations().GetTenantEntryAsync("openai", "gpt-4o"))
            .Value.ShouldNotBeNull();
        TenantProviderEnablementInspectionResult platform = (await Operations()
            .GetTenantEnablementAsync(TenantId, "openai", "gpt-4o")).Value.ShouldNotBeNull();

        list.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        list.Entries.ShouldBeEmpty();
        list.ProjectedCommandMessageIds.ShouldBeNull();
        detail.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        detail.Entries.ShouldBeEmpty();
        platform.Status.ShouldBe(ProviderCatalogInspectionStatus.Unavailable);
        platform.Enabled.ShouldBeNull();
        platform.Revision.ShouldBeNull();
        platform.ProjectedCommandMessageIds.ShouldBeNull();
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    private void SeedTenantDecisionView()
    {
        SeedProjectedEntry(1);
        var tenant = new TenantProviderEnablementReadModel();
        tenant.State.Apply(new TenantProviderModelEnablementSet(TenantId, "openai", "gpt-4o", true, 1,
            "operator", null));
        tenant.LastSequenceNumber = 1;
        _store.Seed(StoreName, TenantProviderEnablementReadModelAddresses.Detail(TenantId), tenant);
    }

    private static CreateProviderModelEntry CreateCommand()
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
            "cfg-openai-gpt4o",
            new ProviderModelPricing("USD", 0.002m, 0.008m, 0),
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1));

    private static UpdateProviderModelEntry UpdateCommand()
        => new("openai", "gpt-4o", "OpenAI GPT-4o", true, 128_000, 16_000,
            new ProviderModelTimeoutPolicy(30_000, 3), ProviderModelCapabilityFlags.Streaming, "cfg-openai-gpt4o",
            new ProviderModelPricing("USD", 0.003m, 0.009m, 2), 1,
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1));

    private static ProviderCatalogEntryView SelectableEntry(int capabilityVersion)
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
            capabilityVersion,
            new ProviderModelPricing("USD", 0.002m, 0.008m, 1),
            new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1));

    private sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
