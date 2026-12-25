using System.Text.Json;

using Hexalith.Agents.Agent;
using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.Agent.Events;
using Hexalith.Agents.Contracts.Agent.Events.Rejections;

using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;

using Shouldly;

using static Hexalith.Agents.Tests.AgentTestData;

namespace Hexalith.Agents.Tests;

/// <summary>
/// Verifies the bounded command result evidence used to correlate setup writes with their projected version.
/// </summary>
public sealed class AgentSetupDomainResultTests
{
    public static TheoryData<string> EventfulCommandNames()
    {
        TheoryData<string> names = [];
        foreach ((string commandName, DomainResult _, int _) in EventfulCases())
        {
            names.Add(commandName);
        }

        return names;
    }

    public static TheoryData<string> NoOpCommandNames()
    {
        TheoryData<string> names = [];
        foreach ((string commandName, DomainResult _, int _) in NoOpCases())
        {
            names.Add(commandName);
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(EventfulCommandNames))]
    public void Every_eventful_setup_handler_carries_applied_effect_and_its_emitted_version(string commandName)
    {
        (DomainResult result, int expectedVersion) = EventfulCase(commandName);

        result.IsSuccess.ShouldBeTrue(commandName);
        IEventPayload emitted = result.Events.Single();
        int emittedVersion = ConfigurationVersionOf(emitted);
        emittedVersion.ShouldBe(expectedVersion, commandName);
        AssertPayload(result, "Applied", emittedVersion, commandName);
    }

    [Theory]
    [MemberData(nameof(NoOpCommandNames))]
    public void Every_noop_capable_setup_handler_carries_already_applied_effect_and_its_unchanged_version(string commandName)
    {
        (DomainResult result, int unchangedVersion) = NoOpCase(commandName);

        result.IsNoOp.ShouldBeTrue(commandName);
        AssertPayload(result, "AlreadyApplied", unchangedVersion, commandName);
    }

    [Theory]
    [MemberData(nameof(NoOpCommandNames))]
    public void Noop_result_payload_survives_the_domain_service_wire_contract(string commandName)
    {
        // The wire result is the first hop out of the aggregate. Preserving the no-op payload is what makes an
        // AlreadyApplied receipt correlatable at the operations boundary.
        (DomainResult result, int unchangedVersion) = NoOpCase(commandName);

        DomainServiceWireResult wire = DomainServiceWireResult.FromDomainResult(result);

        wire.Events.ShouldBeEmpty(commandName);
        wire.IsRejection.ShouldBeFalse(commandName);
        wire.ResultPayload.ShouldBe(result.ResultPayload, commandName);
        using JsonDocument payload = JsonDocument.Parse(wire.ResultPayload.ShouldNotBeNull(commandName));
        payload.RootElement.GetProperty("effect").GetString().ShouldBe("AlreadyApplied", commandName);
        payload.RootElement.GetProperty("configurationVersion").GetInt32().ShouldBe(unchangedVersion, commandName);
    }

    [Theory]
    [MemberData(nameof(EventfulCommandNames))]
    public void Applied_result_payload_survives_the_domain_service_wire_contract(string commandName)
    {
        // The wire result is the first hop out of the aggregate. Preserving the success payload is what makes an
        // Applied receipt correlatable at the operations boundary.
        (DomainResult result, int appliedVersion) = EventfulCase(commandName);

        DomainServiceWireResult wire = DomainServiceWireResult.FromDomainResult(result);

        wire.Events.ShouldNotBeEmpty(commandName);
        wire.IsRejection.ShouldBeFalse(commandName);
        wire.ResultPayload.ShouldBe(result.ResultPayload, commandName);
        using JsonDocument payload = JsonDocument.Parse(wire.ResultPayload.ShouldNotBeNull(commandName));
        payload.RootElement.GetProperty("effect").GetString().ShouldBe("Applied", commandName);
        payload.RootElement.GetProperty("configurationVersion").GetInt32().ShouldBe(appliedVersion, commandName);
    }

    private static (DomainResult Result, int Version) EventfulCase(string commandName)
    {
        foreach ((string name, DomainResult result, int version) in EventfulCases())
        {
            if (name == commandName)
            {
                return (result, version);
            }
        }

        throw new InvalidOperationException($"Unknown eventful case '{commandName}'.");
    }

    private static (DomainResult Result, int Version) NoOpCase(string commandName)
    {
        foreach ((string name, DomainResult result, int version) in NoOpCases())
        {
            if (name == commandName)
            {
                return (result, version);
            }
        }

        throw new InvalidOperationException($"Unknown no-op case '{commandName}'.");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Unattested_enablement_never_returns_an_applied_or_already_applied_receipt(bool historical, bool auditResolved)
    {
        AgentState state = StateLaunchReady(ValidCreate());
        if (historical)
        {
            state.Apply(new AgentProductionLikeGenerationEnabled(AgentId, state.ConfigurationVersion + 1));
        }

        DomainResult result = AgentAggregate.Handle(new EnableProductionLikeGeneration(), state, EnableEnvelope(auditResolved));
        result.IsRejection.ShouldBeTrue();
        result.IsNoOp.ShouldBeFalse();
        result.ResultPayload.ShouldBeNull();
        result.Events.ShouldHaveSingleItem().ShouldBeOfType<AgentProductionLikeGenerationBlockedRejection>()
            .Blockers.ShouldContain(AgentLaunchReadinessBlocker.PayloadProtectionUnavailable);

        DomainServiceWireResult wire = DomainServiceWireResult.FromDomainResult(result);
        wire.IsRejection.ShouldBeTrue();
        wire.ResultPayload.ShouldBeNull();
        wire.Events.ShouldHaveSingleItem();
    }

    [Fact]
    public void Domain_rejection_carries_no_result_payload()
    {
        var command = new UpdateAgentConfiguration("hexa", null, ValidInstructions);

        DomainResult result = AgentAggregate.Handle(command, state: null, Envelope(command));

        result.IsRejection.ShouldBeTrue();
        result.ResultPayload.ShouldBeNull();
    }

    private static IEnumerable<(string CommandName, DomainResult Result, int ExpectedVersion)> EventfulCases()
    {
        CreateAgent create = ValidCreate();
        yield return (nameof(CreateAgent), AgentAggregate.Handle(create, state: null, Envelope(create)), 1);

        AgentState updateState = StateWith(create);
        var update = new UpdateAgentConfiguration(
            "renamed hexa",
            null,
            "You are hexa with updated, careful instructions.");
        yield return (
            nameof(UpdateAgentConfiguration),
            AgentAggregate.Handle(update, updateState, Envelope(update)),
            updateState.ConfigurationVersion + 1);

        AgentState activationState = StateWithSelectedProvider(create);
        var activate = new ActivateAgent();
        yield return (
            nameof(ActivateAgent),
            AgentAggregate.Handle(activate, activationState, ActivateEnvelope(expectedConfigurationVersion: activationState.ConfigurationVersion)),
            activationState.ConfigurationVersion + 1);

        AgentState disableState = StateWith(create);
        var disable = new DisableAgent();
        yield return (
            nameof(DisableAgent),
            AgentAggregate.Handle(disable, disableState, Envelope(disable)),
            disableState.ConfigurationVersion + 1);

        AgentState linkState = StateWith(create);
        var link = new LinkAgentPartyIdentity(LinkedPartyId);
        yield return (
            nameof(LinkAgentPartyIdentity),
            AgentAggregate.Handle(link, linkState, LinkEnvelope(link)),
            linkState.ConfigurationVersion + 1);

        AgentState replaceState = StateWithLinkedParty(create);


        AgentState providerState = StateWith(create);
        var provider = new SelectAgentProviderModel(SelectedProviderId, SelectedModelId, SelectedCapabilityVersion);
        yield return (
            nameof(SelectAgentProviderModel),
            AgentAggregate.Handle(provider, providerState, SelectEnvelope(provider)),
            providerState.ConfigurationVersion + 1);

        AgentState responseModeState = StateWith(create);
        var responseMode = new ConfigureAgentResponseMode(AgentResponseMode.Automatic);
        yield return (
            nameof(ConfigureAgentResponseMode),
            AgentAggregate.Handle(responseMode, responseModeState, Envelope(responseMode)),
            responseModeState.ConfigurationVersion + 1);

        AgentState approverState = StateWith(create);
        var approver = new ConfigureAgentApproverPolicy(SampleApproverPolicy);
        yield return (
            nameof(ConfigureAgentApproverPolicy),
            AgentAggregate.Handle(approver, approverState, Envelope(approver)),
            approverState.ConfigurationVersion + 1);

        AgentState contentSafetyState = StateWith(create);
        var contentSafety = new ConfigureAgentContentSafetyPolicy(SampleContentSafetyConfiguration);
        yield return (
            nameof(ConfigureAgentContentSafetyPolicy),
            AgentAggregate.Handle(contentSafety, contentSafetyState, Envelope(contentSafety)),
            contentSafetyState.ConfigurationVersion + 1);

        AgentState readinessState = StateWith(create);
        var readiness = new RecordAgentLaunchReadiness(SampleLaunchReadiness);
        yield return (
            nameof(RecordAgentLaunchReadiness),
            AgentAggregate.Handle(readiness, readinessState, Envelope(readiness)),
            readinessState.ConfigurationVersion + 1);
    }

    private static IEnumerable<(string CommandName, DomainResult Result, int UnchangedVersion)> NoOpCases()
    {
        CreateAgent create = ValidCreate();
        AgentState createState = StateWith(create);
        yield return (nameof(CreateAgent), AgentAggregate.Handle(create, createState, Envelope(create)), createState.ConfigurationVersion);

        AgentState updateState = StateWith(create);
        var update = new UpdateAgentConfiguration(create.DisplayName, create.Description, create.Instructions);
        yield return (
            nameof(UpdateAgentConfiguration),
            AgentAggregate.Handle(update, updateState, Envelope(update)),
            updateState.ConfigurationVersion);

        AgentState activationState = ActiveStateWith(create);
        var activate = new ActivateAgent();
        yield return (
            nameof(ActivateAgent),
            AgentAggregate.Handle(
                activate,
                activationState,
                ActivateEnvelope(expectedConfigurationVersion: activationState.ConfigurationVersion)),
            activationState.ConfigurationVersion);

        AgentState disableState = DisabledStateWith(create);
        var disable = new DisableAgent();
        yield return (
            nameof(DisableAgent),
            AgentAggregate.Handle(disable, disableState, Envelope(disable)),
            disableState.ConfigurationVersion);

        AgentState linkState = StateWithLinkedParty(create);
        var link = new LinkAgentPartyIdentity(LinkedPartyId);
        yield return (
            nameof(LinkAgentPartyIdentity),
            AgentAggregate.Handle(link, linkState, LinkEnvelope(link)),
            linkState.ConfigurationVersion);

        AgentState replaceState = StateWithLinkedParty(create);
        var replace = new ReplaceAgentPartyIdentity(LinkedPartyId);
        yield return (
            nameof(ReplaceAgentPartyIdentity),
            AgentAggregate.Handle(replace, replaceState, LinkEnvelope(replace)),
            replaceState.ConfigurationVersion);

        AgentState providerState = StateWithSelectedProvider(create);
        var provider = new SelectAgentProviderModel(SelectedProviderId, SelectedModelId, SelectedCapabilityVersion);
        yield return (
            nameof(SelectAgentProviderModel),
            AgentAggregate.Handle(provider, providerState, SelectEnvelope(provider)),
            providerState.ConfigurationVersion);

        AgentState responseModeState = StateWithResponseMode(create);
        var responseMode = new ConfigureAgentResponseMode(AgentResponseMode.Automatic);
        yield return (
            nameof(ConfigureAgentResponseMode),
            AgentAggregate.Handle(responseMode, responseModeState, Envelope(responseMode)),
            responseModeState.ConfigurationVersion);

        AgentState approverState = StateWithApproverPolicy(create);
        var approver = new ConfigureAgentApproverPolicy(SampleApproverPolicy);
        yield return (
            nameof(ConfigureAgentApproverPolicy),
            AgentAggregate.Handle(approver, approverState, Envelope(approver)),
            approverState.ConfigurationVersion);

        AgentState contentSafetyState = StateWithContentSafety(create);
        var contentSafety = new ConfigureAgentContentSafetyPolicy(SampleContentSafetyConfiguration);
        yield return (
            nameof(ConfigureAgentContentSafetyPolicy),
            AgentAggregate.Handle(contentSafety, contentSafetyState, Envelope(contentSafety)),
            contentSafetyState.ConfigurationVersion);

        AgentState readinessState = StateWithLaunchReadiness(create);
        var readiness = new RecordAgentLaunchReadiness(SampleLaunchReadiness);
        yield return (
            nameof(RecordAgentLaunchReadiness),
            AgentAggregate.Handle(readiness, readinessState, Envelope(readiness)),
            readinessState.ConfigurationVersion);
    }

    private static int ConfigurationVersionOf(IEventPayload payload)
        => payload switch
        {
            AgentCreated value => value.ConfigurationVersion,
            AgentConfigurationUpdated value => value.ConfigurationVersion,
            AgentActivated value => value.ConfigurationVersion,
            AgentDisabled value => value.ConfigurationVersion,
            AgentPartyIdentityLinked value => value.ConfigurationVersion,
            AgentPartyIdentityReplaced value => value.ConfigurationVersion,
            AgentProviderModelSelected value => value.ConfigurationVersion,
            AgentResponseModeConfigured value => value.ConfigurationVersion,
            AgentApproverPolicyConfigured value => value.ConfigurationVersion,
            AgentContentSafetyPolicyConfigured value => value.ConfigurationVersion,
            AgentLaunchReadinessRecorded value => value.ConfigurationVersion,
            _ => throw new InvalidOperationException($"Unexpected setup event '{payload.GetType().Name}'."),
        };

    private static void AssertPayload(
        DomainResult result,
        string expectedEffect,
        int expectedVersion,
        string commandName)
    {
        using JsonDocument payload = JsonDocument.Parse(result.ResultPayload.ShouldNotBeNull(commandName));
        payload.RootElement.EnumerateObject().Count().ShouldBe(2, commandName);
        payload.RootElement.GetProperty("effect").GetString().ShouldBe(expectedEffect, commandName);
        payload.RootElement.GetProperty("configurationVersion").GetInt32().ShouldBe(expectedVersion, commandName);
    }
}
