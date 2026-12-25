using System.Text.Json;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Events;
using Hexalith.Agents.Contracts.Agent.Events.Rejections;
using Hexalith.Agents.Contracts.AgentInteraction;

using Shouldly;

namespace Hexalith.Agents.Contracts.Tests;

/// <summary>
/// Serialization gap-fill for the Agent public surface (AC1–AC4; AD-2, AD-14). The dev-story suite round-trips
/// only <see cref="AgentCreated"/> and the lifecycle/blocker enums; durable event sourcing replays <em>every</em>
/// event and rejection type, so each must survive System.Text.Json — including the
/// <see cref="AgentActivationBlockedRejection"/> blocker collection and the enum-bearing
/// <see cref="AgentLifecycleStateAlreadySetRejection"/>. These tests round-trip the remaining success events, all
/// rejection events, the safe status view, and assert the lifecycle/blocker enums fail safe to
/// <see cref="AgentLifecycleStatus.Unknown"/> / <see cref="AgentActivationBlocker.Unknown"/> when absent.
/// </summary>
public sealed class AgentContractsRoundTripTests
{
    // ===== Success events =====

    [Fact]
    public void Configuration_updated_event_round_trips_through_system_text_json()
    {
        var updated = new AgentConfigurationUpdated(
            "hexa",
            "Hexa Renamed",
            "Updated description",
            "You are hexa, an updated and careful enterprise assistant.",
            InstructionsChanged: true,
            ConfigurationVersion: 2,
            InstructionsVersion: 2);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(updated);

        JsonSerializer.Deserialize<AgentConfigurationUpdated>(bytes).ShouldBe(updated);
    }

    [Fact]
    public void Configuration_updated_event_round_trips_with_a_null_description()
    {
        var updated = new AgentConfigurationUpdated(
            "hexa",
            "Hexa Renamed",
            Description: null,
            "You are hexa, an updated and careful enterprise assistant.",
            InstructionsChanged: false,
            ConfigurationVersion: 3,
            InstructionsVersion: 2);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(updated);

        JsonSerializer.Deserialize<AgentConfigurationUpdated>(bytes).ShouldBe(updated);
    }

    [Fact]
    public void Activated_event_round_trips_through_system_text_json()
    {
        var activated = new AgentActivated("hexa") { ConfigurationVersion = 4 };

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(activated);

        JsonSerializer.Deserialize<AgentActivated>(bytes).ShouldBe(activated);
    }

    [Fact]
    public void Disabled_event_round_trips_through_system_text_json()
    {
        var disabled = new AgentDisabled("hexa") { ConfigurationVersion = 5 };

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(disabled);

        JsonSerializer.Deserialize<AgentDisabled>(bytes).ShouldBe(disabled);
    }

    [Fact]
    public void Legacy_lifecycle_events_without_a_configuration_version_deserialize_with_the_zero_sentinel()
    {
        const string json = "{\"AgentId\":\"hexa\"}";

        JsonSerializer.Deserialize<AgentActivated>(json).ShouldNotBeNull().ConfigurationVersion.ShouldBe(0);
        JsonSerializer.Deserialize<AgentDisabled>(json).ShouldNotBeNull().ConfigurationVersion.ShouldBe(0);
    }

    // ===== Rejection events =====

    [Fact]
    public void Administration_denied_rejection_round_trips_through_system_text_json()
    {
        var rejection = new AgentAdministrationDeniedRejection("hexa", "intruder", "CreateAgent");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<AgentAdministrationDeniedRejection>(bytes).ShouldBe(rejection);
    }

    [Fact]
    public void Not_found_rejection_round_trips_through_system_text_json()
    {
        var rejection = new AgentNotFoundRejection("hexa");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<AgentNotFoundRejection>(bytes).ShouldBe(rejection);
    }

    [Fact]
    public void Already_exists_rejection_round_trips_through_system_text_json()
    {
        var rejection = new AgentAlreadyExistsRejection("hexa");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<AgentAlreadyExistsRejection>(bytes).ShouldBe(rejection);
    }

    [Fact]
    public void Invalid_configuration_rejection_round_trips_through_system_text_json()
    {
        var rejection = new InvalidAgentConfigurationRejection("hexa", "DisplayName must not exceed 256 characters.");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<InvalidAgentConfigurationRejection>(bytes).ShouldBe(rejection);
    }

    [Fact]
    public void Lifecycle_already_set_rejection_round_trips_with_enum_status()
    {
        var rejection = new AgentLifecycleStateAlreadySetRejection(
            "hexa",
            AgentLifecycleStatus.Disabled,
            AgentLifecycleStatus.Disabled,
            "DisableAgent");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<AgentLifecycleStateAlreadySetRejection>(bytes).ShouldBe(rejection);
    }

    [Fact]
    public void Activation_blocked_rejection_round_trips_the_blocker_collection()
    {
        var rejection = new AgentActivationBlockedRejection(
            "hexa",
            [AgentActivationBlocker.MissingDisplayName, AgentActivationBlocker.InvalidInstructions]);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        AgentActivationBlockedRejection? roundTripped = JsonSerializer.Deserialize<AgentActivationBlockedRejection>(bytes);
        roundTripped.ShouldNotBeNull();
        roundTripped.AgentId.ShouldBe("hexa");
        // The blockers survive in order and by name (compared element-wise, not by list reference).
        roundTripped.Blockers.ShouldBe(rejection.Blockers);
    }

    [Fact]
    public void Activation_configuration_version_mismatch_rejection_round_trips_the_retained_versions()
    {
        var rejection = new AgentActivationConfigurationVersionMismatchRejection(
            "hexa",
            ExpectedConfigurationVersion: 17,
            ActualConfigurationVersion: 19);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<AgentActivationConfigurationVersionMismatchRejection>(bytes).ShouldBe(rejection);
    }

    // ===== Safe status view =====

    [Fact]
    public void Status_view_round_trips_through_system_text_json_without_instructions_text()
    {
        var view = new AgentStatusView(
            "hexa",
            "acme",
            "Hexa Assistant",
            "Tenant governed assistant",
            AgentLifecycleStatus.Draft,
            ConfigurationVersion: 1,
            HasInstructions: true,
            InstructionsValid: false,
            InstructionsVersion: 1,
            HasPartyIdentity: false,
            HasProviderSelection: true,
            SelectedProviderId: "openai",
            SelectedModelId: "gpt-4o",
            ResponseMode: AgentResponseMode.Confirmation,
            HasApproverPolicy: true,
            ApproverPolicyDisclosure: ApproverPolicyBasisDisclosure.OperatorOnly,
            ApproverPolicyVersion: 2,
            HasContentSafetyPolicy: true,
            ContentSafetyPolicyVersion: 3,
            HasAutomaticContentSafetyOverride: false,
            HasConfirmationContentSafetyOverride: true,
            [AgentActivationBlocker.InvalidInstructions, AgentActivationBlocker.MissingPartyIdentity],
            [AgentLaunchReadinessBlocker.MissingLaunchMetrics, AgentLaunchReadinessBlocker.UnresolvedAuditGovernance],
            ProductionLikeGenerationEnabled: false);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(view);

        AgentStatusView? roundTripped = JsonSerializer.Deserialize<AgentStatusView>(bytes);
        roundTripped.ShouldNotBeNull();
        roundTripped.LaunchReadinessBlockers.ShouldBe(view.LaunchReadinessBlockers);
        roundTripped.ProductionLikeGenerationEnabled.ShouldBe(view.ProductionLikeGenerationEnabled);
        roundTripped.AgentId.ShouldBe(view.AgentId);
        roundTripped.Lifecycle.ShouldBe(view.Lifecycle);
        roundTripped.ConfigurationVersion.ShouldBe(view.ConfigurationVersion);
        roundTripped.HasInstructions.ShouldBe(view.HasInstructions);
        roundTripped.InstructionsValid.ShouldBe(view.InstructionsValid);
        roundTripped.InstructionsVersion.ShouldBe(view.InstructionsVersion);
        roundTripped.HasPartyIdentity.ShouldBe(view.HasPartyIdentity);
        roundTripped.HasProviderSelection.ShouldBe(view.HasProviderSelection);
        roundTripped.SelectedProviderId.ShouldBe(view.SelectedProviderId);
        roundTripped.SelectedModelId.ShouldBe(view.SelectedModelId);
        roundTripped.ResponseMode.ShouldBe(view.ResponseMode);
        roundTripped.HasApproverPolicy.ShouldBe(view.HasApproverPolicy);
        roundTripped.ApproverPolicyDisclosure.ShouldBe(view.ApproverPolicyDisclosure);
        roundTripped.ApproverPolicyVersion.ShouldBe(view.ApproverPolicyVersion);
        roundTripped.HasContentSafetyPolicy.ShouldBe(view.HasContentSafetyPolicy);
        roundTripped.ContentSafetyPolicyVersion.ShouldBe(view.ContentSafetyPolicyVersion);
        roundTripped.HasAutomaticContentSafetyOverride.ShouldBe(view.HasAutomaticContentSafetyOverride);
        roundTripped.HasConfirmationContentSafetyOverride.ShouldBe(view.HasConfirmationContentSafetyOverride);
        roundTripped.ActivationBlockers.ShouldBe(view.ActivationBlockers);
    }

    // ===== Story 4.4 launch-readiness contracts (events, rejections, value objects, view) =====

    private static AgentLaunchReadiness SampleReadiness() => new(
        [
            new LaunchMetricDefinition("SM-2", LaunchMetricClassification.Primary, "numerator", "denominator", 0.30m, "14 days", "cohort A"),
            new LaunchMetricDefinition("SM-C1", LaunchMetricClassification.Counter, "blocks", "calls", 0.05m, "7 days", "all"),
        ],
        [
            new ResponseModeLatencyTarget(AgentResponseMode.Automatic, 4000),
            new ResponseModeLatencyTarget(AgentResponseMode.Confirmation, 8000),
        ],
        CostControlPosture.Budgets,
        CostPostureNote: null,
        ContextPolicyReference: "full-conversation-v1");

    [Fact]
    public void Launch_readiness_value_object_round_trips_with_metric_and_latency_lists()
    {
        AgentLaunchReadiness readiness = SampleReadiness();

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(readiness);

        AgentLaunchReadiness? roundTripped = JsonSerializer.Deserialize<AgentLaunchReadiness>(bytes);
        roundTripped.ShouldNotBeNull();
        roundTripped.Metrics.ShouldBe(readiness.Metrics);
        roundTripped.LatencyTargets.ShouldBe(readiness.LatencyTargets);
        roundTripped.CostPosture.ShouldBe(CostControlPosture.Budgets);
        roundTripped.ContextPolicyReference.ShouldBe("full-conversation-v1");
    }

    [Fact]
    public void Launch_readiness_recorded_event_round_trips_through_system_text_json()
    {
        var recorded = new AgentLaunchReadinessRecorded("hexa", SampleReadiness(), LaunchReadinessVersion: 1, ConfigurationVersion: 2);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(recorded);

        AgentLaunchReadinessRecorded? roundTripped = JsonSerializer.Deserialize<AgentLaunchReadinessRecorded>(bytes);
        roundTripped.ShouldNotBeNull();
        roundTripped.AgentId.ShouldBe("hexa");
        roundTripped.LaunchReadinessVersion.ShouldBe(1);
        roundTripped.ConfigurationVersion.ShouldBe(2);
        roundTripped.Readiness.Metrics.ShouldBe(recorded.Readiness.Metrics);
    }

    [Fact]
    public void Production_like_generation_enabled_event_round_trips_through_system_text_json()
    {
        var enabled = new AgentProductionLikeGenerationEnabled("hexa", ConfigurationVersion: 5);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(enabled);

        JsonSerializer.Deserialize<AgentProductionLikeGenerationEnabled>(bytes).ShouldBe(enabled);
    }

    [Fact]
    public void Launch_readiness_rejection_round_trips_through_system_text_json()
    {
        var rejection = new AgentLaunchReadinessRejection("hexa", "A cost-control posture must be specified.");

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        JsonSerializer.Deserialize<AgentLaunchReadinessRejection>(bytes).ShouldBe(rejection);
    }

    [Fact]
    public void Production_like_generation_blocked_rejection_round_trips_the_blocker_collection()
    {
        var rejection = new AgentProductionLikeGenerationBlockedRejection(
            "hexa",
            [AgentLaunchReadinessBlocker.MissingLaunchMetrics, AgentLaunchReadinessBlocker.UnresolvedAuditGovernance, AgentLaunchReadinessBlocker.PayloadProtectionUnavailable]);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(rejection);

        AgentProductionLikeGenerationBlockedRejection? roundTripped = JsonSerializer.Deserialize<AgentProductionLikeGenerationBlockedRejection>(bytes);
        roundTripped.ShouldNotBeNull();
        roundTripped.AgentId.ShouldBe("hexa");
        roundTripped.Blockers.ShouldBe(rejection.Blockers);
    }

    [Fact]
    public void Launch_readiness_view_round_trips_through_system_text_json()
    {
        var view = new AgentLaunchReadinessView(
            SampleReadiness().Metrics,
            SampleReadiness().LatencyTargets,
            CostControlPosture.Budgets,
            LaunchReadinessVersion: 2,
            HasContentSafetyPolicy: true,
            HasContextPolicy: true,
            ProductionLikeGenerationEnabled: false,
            [AgentLaunchReadinessBlocker.UnresolvedAuditGovernance, AgentLaunchReadinessBlocker.PayloadProtectionUnavailable]);

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(view);

        AgentLaunchReadinessView? roundTripped = JsonSerializer.Deserialize<AgentLaunchReadinessView>(bytes);
        roundTripped.ShouldNotBeNull();
        roundTripped.Metrics.ShouldBe(view.Metrics);
        roundTripped.LatencyTargets.ShouldBe(view.LatencyTargets);
        roundTripped.CostPosture.ShouldBe(view.CostPosture);
        roundTripped.LaunchReadinessVersion.ShouldBe(view.LaunchReadinessVersion);
        roundTripped.HasContentSafetyPolicy.ShouldBe(view.HasContentSafetyPolicy);
        roundTripped.HasContextPolicy.ShouldBe(view.HasContextPolicy);
        roundTripped.ProductionLikeGenerationEnabled.ShouldBe(view.ProductionLikeGenerationEnabled);
        roundTripped.Blockers.ShouldBe(view.Blockers);
    }

    // ===== Story 4.4 additive enums: stable ordinals + fail-safe Unknown sentinel =====

    [Fact]
    public void Launch_readiness_blocker_ordinals_are_stable_and_additive()
    {
        // AD-17: the documented ordinals must not shift (downstream persisted blockers depend on them).
        ((int)AgentLaunchReadinessBlocker.Unknown).ShouldBe(0);
        ((int)AgentLaunchReadinessBlocker.MissingContentSafetyPolicy).ShouldBe(1);
        ((int)AgentLaunchReadinessBlocker.MissingContextPolicy).ShouldBe(2);
        ((int)AgentLaunchReadinessBlocker.MissingLaunchMetrics).ShouldBe(3);
        ((int)AgentLaunchReadinessBlocker.IncompleteLaunchMetricDefinition).ShouldBe(4);
        ((int)AgentLaunchReadinessBlocker.MissingAutomaticLatencyTarget).ShouldBe(5);
        ((int)AgentLaunchReadinessBlocker.MissingConfirmationLatencyTarget).ShouldBe(6);
        ((int)AgentLaunchReadinessBlocker.MissingCostControlPosture).ShouldBe(7);
        ((int)AgentLaunchReadinessBlocker.UnresolvedAuditGovernance).ShouldBe(8);
        ((int)AgentLaunchReadinessBlocker.ProhibitedCostControlPosture).ShouldBe(9);
        ((int)AgentLaunchReadinessBlocker.PayloadProtectionUnavailable).ShouldBe(10);
    }

    [Fact]
    public void Launch_metric_classification_ordinals_are_stable_and_additive()
    {
        // AD-17 / AC2: the primary/secondary/counter classification distinguishes the metric families (SM-1..3 /
        // SM-4..6 / SM-C1..3). The ordinals back governance reporting and must not shift; Unknown stays the sentinel.
        ((int)LaunchMetricClassification.Unknown).ShouldBe(0);
        ((int)LaunchMetricClassification.Primary).ShouldBe(1);
        ((int)LaunchMetricClassification.Secondary).ShouldBe(2);
        ((int)LaunchMetricClassification.Counter).ShouldBe(3);
    }

    [Fact]
    public void Cost_control_posture_ordinals_are_stable_and_additive()
    {
        // AD-17 / AC3: the recorded cost-control posture kind is persisted; its ordinals must not shift. Unknown
        // (ordinal 0) is the not-yet-decided sentinel that fails readiness recording.
        ((int)CostControlPosture.Unknown).ShouldBe(0);
        ((int)CostControlPosture.Quotas).ShouldBe(1);
        ((int)CostControlPosture.Budgets).ShouldBe(2);
        ((int)CostControlPosture.ProviderModelLimits).ShouldBe(3);
#pragma warning disable CS0618 // Verify immutable historical identities.
        ((int)CostControlPosture.ReportingOnlyMonitoring).ShouldBe(4);
        ((int)CostControlPosture.AcceptedLaunchRisk).ShouldBe(5);
#pragma warning restore CS0618
    }

    [Fact]
    public void Agent_interaction_gate_check_appends_launch_readiness_without_shifting_ordinals()
    {
        // AD-17: Story 4.4 appends LaunchReadiness as the tenth gate check (ordinal 10) AFTER the original nine, so no
        // already-persisted verdict's check is renumbered. Unknown (ordinal 0) stays the absent-check sentinel.
        ((int)AgentInteractionGateCheck.Unknown).ShouldBe(0);
        ((int)AgentInteractionGateCheck.DependencyFreshness).ShouldBe(9);
        ((int)AgentInteractionGateCheck.LaunchReadiness).ShouldBe(10);
        JsonSerializer.Deserialize<AgentInteractionGateCheck>("\"LaunchReadiness\"").ShouldBe(AgentInteractionGateCheck.LaunchReadiness);
    }

    [Fact]
    public void Launch_readiness_enums_serialize_by_name_and_fail_safe_to_unknown()
    {
        default(AgentLaunchReadinessBlocker).ShouldBe(AgentLaunchReadinessBlocker.Unknown);
        JsonSerializer.Serialize(AgentLaunchReadinessBlocker.PayloadProtectionUnavailable).ShouldBe("\"PayloadProtectionUnavailable\"");
        default(LaunchMetricClassification).ShouldBe(LaunchMetricClassification.Unknown);
        default(CostControlPosture).ShouldBe(CostControlPosture.Unknown);
        JsonSerializer.Deserialize<AgentLaunchReadinessBlocker>("\"Unknown\"").ShouldBe(AgentLaunchReadinessBlocker.Unknown);
        JsonSerializer.Deserialize<LaunchMetricClassification>("\"Primary\"").ShouldBe(LaunchMetricClassification.Primary);
        JsonSerializer.Deserialize<CostControlPosture>("\"Budgets\"").ShouldBe(CostControlPosture.Budgets);
        // Serialized by name (not ordinal).
#pragma warning disable CS0618 // Historical values must still serialize by their original names.
        JsonSerializer.Serialize(CostControlPosture.AcceptedLaunchRisk).ShouldBe("\"AcceptedLaunchRisk\"");
#pragma warning restore CS0618
    }

    // ===== Enum fail-safe defaults =====

    [Fact]
    public void Unknown_lifecycle_status_is_the_default_so_absent_values_are_never_active()
    {
        // AD-2 / AC3 fail-safe: an absent/zero lifecycle must never deserialize to Active.
        default(AgentLifecycleStatus).ShouldBe(AgentLifecycleStatus.Unknown);
        JsonSerializer.Deserialize<AgentLifecycleStatus>("\"Unknown\"").ShouldBe(AgentLifecycleStatus.Unknown);
    }

    [Fact]
    public void Unknown_activation_blocker_is_the_default_so_absent_values_are_never_a_concrete_blocker()
    {
        default(AgentActivationBlocker).ShouldBe(AgentActivationBlocker.Unknown);
        JsonSerializer.Deserialize<AgentActivationBlocker>("\"Unknown\"").ShouldBe(AgentActivationBlocker.Unknown);
    }

    [Theory]
    [InlineData("ReportingOnlyMonitoring", 4)]
    [InlineData("AcceptedLaunchRisk", 5)]
    public void ProhibitedHistoricalPosturesRetainNamesOrdinalsAndObsoleteMetadata(string name, int ordinal)
    {
        var value = (CostControlPosture)ordinal;
        Enum.GetName(value).ShouldBe(name);
        JsonSerializer.Serialize(value).ShouldBe($"\"{name}\"");
        JsonSerializer.Deserialize<CostControlPosture>($"\"{name}\"").ShouldBe(value);
        JsonSerializer.Deserialize<CostControlPosture>(ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(value);
        JsonSerializer.Deserialize<CostControlPosture>($"\"{ordinal}\"").ShouldBe(value);
        object[] attributes = typeof(CostControlPosture).GetField(name)!.GetCustomAttributes(typeof(ObsoleteAttribute), false);
        var obsolete = attributes.ShouldHaveSingleItem().ShouldBeOfType<ObsoleteAttribute>();
        obsolete.IsError.ShouldBeFalse();
        obsolete.Message.ShouldNotBeNull().ShouldContain("prohibited");
    }

    [Theory]
    [InlineData("999")]
    [InlineData("-1")]
    [InlineData("\"FuturePosture\"")]
    [InlineData("null")]
    public void UnknownCostPosturesRetainFallbackCompatibility(string json)
        => JsonSerializer.Deserialize<CostControlPosture>(json).ShouldBe(CostControlPosture.Unknown);

}
