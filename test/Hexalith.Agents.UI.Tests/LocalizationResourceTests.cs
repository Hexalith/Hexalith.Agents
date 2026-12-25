using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.AgentInteraction;
using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.UI.Components.Shared;
using Hexalith.Agents.UI.Resources;

using Shouldly;

namespace Hexalith.Agents.UI.Tests;

/// <summary>
/// AC5 / Task 3 — every status label, blocker reason, response-mode label, disclosure, source kind, provider/model
/// state, configuration state, capability, and surface state is one complete localizable whole string (UX-DR14), and
/// a key exists for EVERY enum value in BOTH cultures. The component tests use a key-returning stub localizer, so
/// they cannot detect a missing .resx entry; these tests bind to the real embedded resources to close that gap.
/// </summary>
public sealed class LocalizationResourceTests
{
    private static readonly ResourceManager _resources = new(
        "Hexalith.Agents.UI.Resources.AgentsResources",
        typeof(AgentsResources).Assembly);

    /// <summary>Every resource key the setup surfaces resolve dynamically from an enum value or surface kind.</summary>
    public static IEnumerable<string> EnumDerivedKeys()
    {
        foreach (AgentReadinessState state in Enum.GetValues<AgentReadinessState>())
        {
            yield return AgentReadiness.LabelKeyFor(state);
        }

        foreach (ProviderReadinessState state in Enum.GetValues<ProviderReadinessState>())
        {
            yield return AgentReadiness.LabelKeyFor(state);
        }

        foreach (AgentActivationBlocker blocker in Enum.GetValues<AgentActivationBlocker>())
        {
            yield return AgentReadiness.BlockerKeyFor(blocker);
        }

        foreach (AgentLifecycleStatus lifecycle in Enum.GetValues<AgentLifecycleStatus>())
        {
            yield return $"Agents.Lifecycle.{lifecycle}";
        }

        foreach (AgentResponseMode mode in Enum.GetValues<AgentResponseMode>())
        {
            yield return $"Agents.ResponseMode.{mode}";
        }

        foreach (ApproverPolicyBasisDisclosure disclosure in Enum.GetValues<ApproverPolicyBasisDisclosure>())
        {
            yield return $"Agents.ApproverPolicy.Disclosure.{disclosure}";
        }

        foreach (ApproverPolicySourceKind kind in Enum.GetValues<ApproverPolicySourceKind>())
        {
            yield return $"Agents.ApproverPolicy.SourceKind.{kind}";
        }

        foreach (ProviderModelStatus status in Enum.GetValues<ProviderModelStatus>())
        {
            yield return $"Agents.ProviderCatalog.ModelStatus.{status}";
        }

        foreach (ProviderConfigurationState state in Enum.GetValues<ProviderConfigurationState>())
        {
            yield return $"Agents.ProviderCatalog.ConfigurationState.{state}";
        }

        foreach (ProviderModelCapabilityFlags flag in Enum.GetValues<ProviderModelCapabilityFlags>())
        {
            yield return $"Agents.ProviderCatalog.Capability.{flag}";
        }

        yield return "Agents.ProviderCatalog.Capability.TextGeneration";

        foreach (AgentSetupTruthState truth in Enum.GetValues<AgentSetupTruthState>())
        {
            yield return $"Agents.ProviderCatalog.Truth.Stage.{truth}";
        }

        foreach (AgentSetupFreshness freshness in Enum.GetValues<AgentSetupFreshness>())
        {
            yield return $"Agents.ProviderCatalog.Freshness.{freshness}";
        }

        yield return "Agents.ProviderCatalog.Action.Create";
        yield return "Agents.ProviderCatalog.Action.Edit";
        yield return "Agents.ProviderCatalog.Action.Save";
        yield return "Agents.ProviderCatalog.Action.Cancel";
        yield return "Agents.ProviderCatalog.Action.Enable";
        yield return "Agents.ProviderCatalog.Action.Disable";
        yield return "Agents.ProviderCatalog.Enablement.CheckPending";
        yield return "Agents.TenantProviders.Training.Allowed";
        yield return "Agents.TenantProviders.Training.NotAllowed";
        yield return "Agents.TenantProviders.Role.PlatformOperator";
        yield return "Agents.ProviderCatalog.Editor.Title";
        yield return "Agents.ProviderCatalog.Editor.ConfigurationReference";
        yield return "Agents.ProviderCatalog.Editor.TimeoutMilliseconds";
        yield return "Agents.ProviderCatalog.Editor.MaxRetries";
        foreach (AgentSetupWriteStatus status in Enum.GetValues<AgentSetupWriteStatus>())
        {
            if (status is not AgentSetupWriteStatus.Submitted)
            {
                yield return $"Agents.ProviderCatalog.Write.Status.{status}";
            }
        }

        foreach (AgentSetupWriteStatus status in Enum.GetValues<AgentSetupWriteStatus>())
        {
            yield return $"Agents.Config.Write.{status}";
        }

        yield return "Agents.Config.Write.Refresh";
        yield return "Agents.Config.Write.Retry";
        yield return "Agents.Config.Write.Abandon";
        yield return "Agents.Config.Write.Abandoned";
        yield return "Agents.Config.Write.Lifetime";
        yield return "Agents.Config.Write.AuthorityPending";
        yield return "Agents.Config.Draft.Diverged";
        yield return "Agents.Config.Draft.LoadSaved";
        yield return "Agents.Config.Write.Confirmed";
        yield return "Agents.Config.Write.Refreshing";
        yield return "Agents.Config.Write.RefreshIncomplete";
        yield return "Agents.Config.Write.RetryUnresolved";

        foreach (AgentSurfaceKind kind in Enum.GetValues<AgentSurfaceKind>())
        {
            yield return $"Agents.Surface.{kind}.Title";
            yield return $"Agents.Surface.{kind}.Message";
        }

        // Story 2.6 — call-status labels + coarse reasons (one whole string per AgentCallStatus value; UX-DR14).
        foreach (AgentCallStatus state in Enum.GetValues<AgentCallStatus>())
        {
            yield return AgentCallStatusPresentation.LabelKeyFor(state);
            if (AgentCallStatusPresentation.ReasonKeyFor(state) is { } reason)
            {
                yield return reason;
            }
        }

        // Story 2.6 — fine-grained safe reasons (one whole string per reason-enum value; UX-DR14).
        foreach (AgentInteractionContextBlockReason r in Enum.GetValues<AgentInteractionContextBlockReason>())
        {
            yield return AgentCallStatusPresentation.ReasonKeyFor(r);
        }

        foreach (AgentOutputGenerationFailureReason r in Enum.GetValues<AgentOutputGenerationFailureReason>())
        {
            yield return AgentCallStatusPresentation.ReasonKeyFor(r);
        }

        foreach (AgentResponsePostingFailureReason r in Enum.GetValues<AgentResponsePostingFailureReason>())
        {
            yield return AgentCallStatusPresentation.ReasonKeyFor(r);
        }

        foreach (AgentInteractionGateOutcome o in Enum.GetValues<AgentInteractionGateOutcome>())
        {
            yield return AgentCallStatusPresentation.ReasonKeyFor(o);
        }

        foreach (AgentInteractionGateCheck c in Enum.GetValues<AgentInteractionGateCheck>())
        {
            yield return AgentCallStatusPresentation.ReasonKeyFor(c);
        }

        // Story 2.6 — nav entry, page header, invocation panel, and feedback whole strings.
        yield return "Agents.Navigation.ConversationCall";
        yield return "Agents.ConversationCall.Title";
        yield return "Agents.ConversationCall.Eyebrow";
        yield return "Agents.ConversationCall.Description";
        yield return "Agents.ConversationCall.Panel.Label";
        yield return "Agents.ConversationCall.Panel.CallLabel";
        yield return "Agents.ConversationCall.Panel.AgentName";
        yield return "Agents.ConversationCall.Panel.Caller.Label";
        yield return "Agents.ConversationCall.Panel.Caller.You";
        yield return "Agents.ConversationCall.Panel.Agent.Label";
        yield return "Agents.ConversationCall.Panel.SourceConversation.Label";
        yield return "Agents.ConversationCall.Panel.Prompt.Label";
        yield return "Agents.ConversationCall.Panel.Prompt.Placeholder";
        yield return "Agents.ConversationCall.Panel.ResponseMode.Label";
        yield return "Agents.ConversationCall.Panel.Implication.Automatic";
        yield return "Agents.ConversationCall.Panel.Implication.Confirmation";
        yield return "Agents.ConversationCall.Panel.Submit";
        yield return "Agents.ConversationCall.Panel.Cancel";
        yield return "Agents.ConversationCall.Panel.Status.Calling";
        yield return "Agents.ConversationCall.Panel.Status.Generating";
        yield return "Agents.ConversationCall.Panel.Status.Posting";
        yield return "Agents.ConversationCall.Panel.Status.Posted";
        yield return "Agents.ConversationCall.Panel.Status.Failed";
        yield return "Agents.ConversationCall.Feedback.Unavailable";

        // Story 3.2 — proposal-state labels (one whole string per shipped ProposedAgentReplyState value; UX-DR14).
        foreach (ProposedAgentReplyState state in Enum.GetValues<ProposedAgentReplyState>())
        {
            yield return ProposedAgentReplyStatePresentation.LabelKeyFor(state);
        }

        // Story 3.2 — proposal-queue nav entry, page chrome, columns, responsibility, expiry, age, filters, and count.
        yield return "Agents.Navigation.ProposalQueue";
        yield return "Agents.ProposalQueue.Title";
        yield return "Agents.ProposalQueue.Eyebrow";
        yield return "Agents.ProposalQueue.Description";
        yield return "Agents.ProposalQueue.ControlsLabel";
        yield return "Agents.ProposalQueue.PendingCount";
        yield return "Agents.ProposalQueue.Column.State";
        yield return "Agents.ProposalQueue.Column.SourceConversation";
        yield return "Agents.ProposalQueue.Column.Caller";
        yield return "Agents.ProposalQueue.Column.Agent";
        yield return "Agents.ProposalQueue.Column.Responsibility";
        yield return "Agents.ProposalQueue.Column.Expiry";
        yield return "Agents.ProposalQueue.Column.Age";
        yield return "Agents.ProposalQueue.Responsibility.You";
        yield return "Agents.ProposalQueue.Responsibility.Approver";
        yield return "Agents.ProposalQueue.Expiry.None";
        yield return "Agents.ProposalQueue.Age.Unknown";
        yield return "Agents.ProposalQueue.Age.LessThanHour";
        yield return "Agents.ProposalQueue.Age.Today";
        yield return "Agents.ProposalQueue.Age.ThisWeek";
        yield return "Agents.ProposalQueue.Age.Older";
        yield return "Agents.ProposalQueue.Filter.NeedsMyAction";
        yield return "Agents.ProposalQueue.Filter.State";
        yield return "Agents.ProposalQueue.Filter.State.All";
        yield return "Agents.ProposalQueue.Filter.Agent";
        yield return "Agents.ProposalQueue.Filter.Agent.All";
        yield return "Agents.ProposalQueue.Filter.SourceConversation";
        yield return "Agents.ProposalQueue.Filter.Caller";
        yield return "Agents.ProposalQueue.Filter.Expiry";
        yield return "Agents.ProposalQueue.Filter.Expiry.Any";
        yield return "Agents.ProposalQueue.Filter.Expiry.ExpiringSoon";
        yield return "Agents.ProposalQueue.Filter.Expiry.Expired";
        yield return "Agents.ProposalQueue.Filter.Expiry.None";

        // Story 3.3 — distinct generated-vs-edited version labels (one whole string per AgentGenerationKind value; UX-DR14).
        foreach (AgentGenerationKind kind in Enum.GetValues<AgentGenerationKind>())
        {
            yield return AgentGenerationKindPresentation.LabelKeyFor(kind);
        }

        // Story 3.3 — proposal-editor whole strings (labels, save/cancel, preserved notice, outcome statuses).
        yield return "Agents.ProposalEditor.Label";
        yield return "Agents.ProposalEditor.Content.Label";
        yield return "Agents.ProposalEditor.Author.Label";
        yield return "Agents.ProposalEditor.Save";
        yield return "Agents.ProposalEditor.Cancel";
        yield return "Agents.ProposalEditor.PriorVersionsPreserved";
        yield return "Agents.ProposalEditor.Status.Edited";
        yield return "Agents.ProposalEditor.Status.NotAuthorized";
        yield return "Agents.ProposalEditor.Status.Unavailable";

        // Story 3.4 — proposal-regenerator whole strings (label, action, preserved notice, outcome statuses).
        yield return "Agents.ProposalRegenerator.Label";
        yield return "Agents.ProposalRegenerator.Regenerate";
        yield return "Agents.ProposalRegenerator.PriorVersionsPreserved";
        yield return "Agents.ProposalRegenerator.Status.Regenerated";
        yield return "Agents.ProposalRegenerator.Status.NotAuthorized";
        yield return "Agents.ProposalRegenerator.Status.Unavailable";
        yield return "Agents.ProposalRegenerator.Status.NotPending";

        // Story 3.5 — proposal-approver whole strings (label, action, selected-version copy, outcome statuses).
        yield return "Agents.ProposalApprover.Label";
        yield return "Agents.ProposalApprover.Approve";
        yield return "Agents.ProposalApprover.ConstrainedUnavailable";
        yield return "Agents.ProposalApprover.SelectedVersion";
        yield return "Agents.ProposalApprover.Status.Approved";
        yield return "Agents.ProposalApprover.Status.PostingPending";
        yield return "Agents.ProposalApprover.Status.Posted";
        yield return "Agents.ProposalApprover.Status.PostingFailed";
        yield return "Agents.ProposalApprover.Status.NotAuthorized";
        yield return "Agents.ProposalApprover.Status.NotPending";
        yield return "Agents.ProposalApprover.Status.Unavailable";

        // Story 3.6 — proposal-rejector whole strings (label, action, rationale selector + options, preserved notice, outcome statuses).
        yield return "Agents.ProposalRejector.Label";
        yield return "Agents.ProposalRejector.Reject";
        yield return "Agents.ProposalRejector.Cancel";
        yield return "Agents.ProposalRejector.RationaleLabel";
        yield return "Agents.ProposalRejector.PriorVersionsPreserved";
        yield return "Agents.ProposalRejector.Status.Rejected";
        yield return "Agents.ProposalRejector.Status.NotAuthorized";
        yield return "Agents.ProposalRejector.Status.NotPending";
        yield return "Agents.ProposalRejector.Status.Unavailable";
        yield return "Agents.ProposalRejector.Rationale.None";
        yield return "Agents.ProposalRejector.Rationale.OffTopic";
        yield return "Agents.ProposalRejector.Rationale.Inaccurate";
        yield return "Agents.ProposalRejector.Rationale.Duplicate";
        yield return "Agents.ProposalRejector.Rationale.PolicyViolation";

        // Story 3.6 — proposal-abandoner whole strings (label, action, preserved notice, outcome statuses).
        yield return "Agents.ProposalAbandoner.Label";
        yield return "Agents.ProposalAbandoner.Abandon";
        yield return "Agents.ProposalAbandoner.Cancel";
        yield return "Agents.ProposalAbandoner.PriorVersionsPreserved";
        yield return "Agents.ProposalAbandoner.Status.Abandoned";
        yield return "Agents.ProposalAbandoner.Status.NotAuthorized";
        yield return "Agents.ProposalAbandoner.Status.NotPending";
        yield return "Agents.ProposalAbandoner.Status.Unavailable";

        // Story 3.6 — terminal proposals route the user to start a new Agent Call (AC4; never styled as a posted message).
        yield return "Agents.ProposalQueue.StartNewCall";

        // Story 3.7 — proposal-detail transition announcements (one whole string per ProposalTransitionKind value; AC4).
        foreach (ProposalTransitionKind transition in Enum.GetValues<ProposalTransitionKind>())
        {
            yield return ProposalTransitionPresentation.LabelKeyFor(transition);
        }

        // Story 3.7 — proposal-detail workspace chrome, metadata fields, posting outcomes, version history, lock/compare/approval.
        yield return "Agents.ProposalDetail.Title";
        yield return "Agents.ProposalDetail.Eyebrow";
        yield return "Agents.ProposalDetail.Description";
        yield return "Agents.ProposalDetail.BackLink";
        yield return "Agents.ProposalDetail.Workspace.Label";
        yield return "Agents.ProposalDetail.NotFound.Title";
        yield return "Agents.ProposalDetail.NotFound.Message";
        yield return "Agents.ProposalDetail.Field.SelectedVersion";
        yield return "Agents.ProposalDetail.Field.SourceConversation";
        yield return "Agents.ProposalDetail.Field.Caller";
        yield return "Agents.ProposalDetail.Field.Agent";
        yield return "Agents.ProposalDetail.Field.Provider";
        yield return "Agents.ProposalDetail.Field.ResponseMode";
        yield return "Agents.ProposalDetail.Field.Expiry";
        yield return "Agents.ProposalDetail.Field.PostingOutcome";
        yield return "Agents.ProposalDetail.Field.State";
        yield return "Agents.ProposalDetail.Field.Created";
        yield return "Agents.ProposalDetail.PostingOutcome.None";
        yield return "Agents.ProposalDetail.PostingOutcome.Approved";
        yield return "Agents.ProposalDetail.PostingOutcome.Pending";
        yield return "Agents.ProposalDetail.PostingOutcome.Posted";
        yield return "Agents.ProposalDetail.PostingOutcome.Failed";
        yield return "Agents.ProposalDetail.VersionHistory.Label";
        yield return "Agents.ProposalDetail.VersionHistory.SelectLabel";
        yield return "Agents.ProposalDetail.VersionHistory.Timestamp.Unknown";
        yield return "Agents.ProposalDetail.VersionHistory.Provider";
        yield return "Agents.ProposalDetail.VersionHistory.Source";
        yield return "Agents.ProposalDetail.VersionHistory.Approved";
        yield return "Agents.ProposalDetail.VersionHistory.Posted";
        yield return "Agents.ProposalDetail.VersionHistory.Selected";
        yield return "Agents.ProposalDetail.SelectionLock.Message";
        yield return "Agents.ProposalDetail.SelectionLock.Review";
        yield return "Agents.ProposalDetail.ActionRail.Label";
        yield return "Agents.ProposalDetail.Compare.Toggle";
        yield return "Agents.ProposalDetail.Compare.Label";
        yield return "Agents.ProposalDetail.Compare.Selected";
        yield return "Agents.ProposalDetail.Compare.Latest";
        yield return "Agents.ProposalDetail.Compare.Close";
        yield return "Agents.ProposalDetail.ApprovalSummary.Label";
        yield return "Agents.ProposalDetail.StartNewCall.Link";

        // Story 3.7 — proposal-queue row → detail deep link.
        yield return "Agents.ProposalQueue.Column.Detail";
        yield return "Agents.ProposalQueue.OpenDetail";

        // Story 4.3 — operational-status presentation: one whole string per canonical status value (AC1; UX-DR14).
        foreach (AgentReadinessStatus status in Enum.GetValues<AgentReadinessStatus>())
        {
            yield return OperationalStatusPresentation.LabelKeyFor(status);
        }

        foreach (ProviderModelReadinessStatus status in Enum.GetValues<ProviderModelReadinessStatus>())
        {
            yield return OperationalStatusPresentation.LabelKeyFor(status);
        }

        foreach (AgentCallOperationStatus status in Enum.GetValues<AgentCallOperationStatus>())
        {
            yield return OperationalStatusPresentation.LabelKeyFor(status);
        }

        foreach (ProposalOperationStatus status in Enum.GetValues<ProposalOperationStatus>())
        {
            yield return OperationalStatusPresentation.LabelKeyFor(status);
        }

        foreach (AuditAvailabilityStatus status in Enum.GetValues<AuditAvailabilityStatus>())
        {
            yield return OperationalStatusPresentation.LabelKeyFor(status);
        }

        // Story 4.3 — recovery-action group heading + guidance (one whole string per RecoveryActionGroup; UX-DR9/14).
        foreach (RecoveryActionGroup group in Enum.GetValues<RecoveryActionGroup>())
        {
            yield return OperationalStatusPresentation.GroupLabelKeyFor(group);
            yield return OperationalStatusPresentation.GuidanceKeyFor(group);
        }

        // Story 4.3 — operational-status page + panel chrome.
        yield return "Agents.Navigation.OperationalStatus";
        yield return "Agents.OperationalStatus.Panel.Label";
        yield return "Agents.OperationalStatus.Title";
        yield return "Agents.OperationalStatus.Eyebrow";
        yield return "Agents.OperationalStatus.Description";
        yield return "Agents.OperationalStatus.Metrics.Label";
        yield return "Agents.OperationalStatus.PendingProposals.Label";
        yield return "Agents.OperationalStatus.GeneratedAt.Label";
        yield return "Agents.OperationalStatus.Links.Label";
        yield return "Agents.OperationalStatus.ProposalsLink";
        yield return "Agents.OperationalStatus.AuditLink";

        // Story 4.3 — audit-evidence page + panel chrome.
        yield return "Agents.Navigation.AuditEvidence";
        yield return "Agents.Audit.Title";
        yield return "Agents.Audit.Eyebrow";
        yield return "Agents.Audit.Description";
        yield return "Agents.Audit.Panel.Label";
        yield return "Agents.Audit.MetadataOnly";
        yield return "Agents.Audit.PostedAuditPending";
        yield return "Agents.Audit.Field.Availability";
        yield return "Agents.Audit.Field.State";
        yield return "Agents.Audit.Field.Caller";
        yield return "Agents.Audit.Field.Agent";
        yield return "Agents.Audit.Field.SourceConversation";
        yield return "Agents.Audit.Field.Provider";
        yield return "Agents.Audit.Field.Model";
        yield return "Agents.Audit.Field.ResponseMode";
        yield return "Agents.Audit.Field.ApprovedVersion";
        yield return "Agents.Audit.Field.PostingOutcome";
        yield return "Agents.Audit.Field.Created";
        yield return "Agents.Audit.Field.Approved";
        yield return "Agents.Audit.Field.Posted";
        yield return "Agents.Audit.Field.Approver";
        yield return "Agents.Audit.Field.PostedMessage";
        yield return "Agents.Audit.GovernanceBlockers.Label";
        yield return "Agents.Audit.None";
        yield return "Agents.Audit.Landing.Description";
        yield return "Agents.Audit.EntryPoints.Label";
        yield return "Agents.Audit.EntryPoint.Overview";
        yield return "Agents.Audit.EntryPoint.OperationalStatus";
        yield return "Agents.Audit.EntryPoint.ProposalDetail";
        yield return "Agents.Audit.EntryPoint.PostedResponse";

        // Story 4.4 — launch-readiness presentation: one whole string per blocker / classification / cost posture and
        // per-mode latency label (UX-DR14). The gate-check reason for the new LaunchReadiness value is already covered
        // by the AgentInteractionGateCheck loop above (AgentCallStatusPresentation.ReasonKeyFor).
        foreach (AgentLaunchReadinessBlocker blocker in Enum.GetValues<AgentLaunchReadinessBlocker>())
        {
            yield return LaunchReadinessPresentation.BlockerKeyFor(blocker);
        }

        foreach (LaunchMetricClassification classification in Enum.GetValues<LaunchMetricClassification>())
        {
            yield return LaunchReadinessPresentation.ClassificationKeyFor(classification);
        }

        foreach (CostControlPosture posture in Enum.GetValues<CostControlPosture>())
        {
            yield return LaunchReadinessPresentation.CostPostureKeyFor(posture);
        }

        foreach (AgentResponseMode mode in Enum.GetValues<AgentResponseMode>())
        {
            yield return LaunchReadinessPresentation.LatencyModeKeyFor(mode);
        }

        // Story 4.4 — launch-readiness page + panel chrome.
        yield return "Agents.Navigation.LaunchReadiness";
        yield return "Agents.LaunchReadiness.Title";
        yield return "Agents.LaunchReadiness.Eyebrow";
        yield return "Agents.LaunchReadiness.Description";
        yield return "Agents.LaunchReadiness.Panel.Label";
        yield return "Agents.LaunchReadiness.ProductionLike.Label";
        yield return "Agents.LaunchReadiness.ProductionLike.Enabled";
        yield return "Agents.LaunchReadiness.ProductionLike.Blocked";
        yield return "Agents.LaunchReadiness.ProductionLike.HistoricallyEnabledBlocked";
        yield return "Agents.LaunchReadiness.ProductionLike.Disabled";
        yield return "Agents.LaunchReadiness.Prerequisites.Label";
        yield return "Agents.LaunchReadiness.ContentSafety.Label";
        yield return "Agents.LaunchReadiness.ContextPolicy.Label";
        yield return "Agents.LaunchReadiness.Present";
        yield return "Agents.LaunchReadiness.Missing";
        yield return "Agents.LaunchReadiness.Version.Label";
        yield return "Agents.LaunchReadiness.Latency.Label";
        yield return "Agents.LaunchReadiness.Latency.Empty";
        yield return "Agents.LaunchReadiness.Latency.Milliseconds";
        yield return "Agents.LaunchReadiness.Metrics.Label";
        yield return "Agents.LaunchReadiness.Metrics.Empty";
        yield return "Agents.LaunchReadiness.Metric.MetricId";
        yield return "Agents.LaunchReadiness.Metric.Classification";
        yield return "Agents.LaunchReadiness.Metric.Numerator";
        yield return "Agents.LaunchReadiness.Metric.Denominator";
        yield return "Agents.LaunchReadiness.Metric.Target";
        yield return "Agents.LaunchReadiness.Metric.Window";
        yield return "Agents.LaunchReadiness.Metric.Cohort";
        yield return "Agents.LaunchReadiness.CostPosture.Label";
        yield return "Agents.LaunchReadiness.Enable.Label";
        yield return "Agents.LaunchReadiness.Enable.Button";
        yield return "Agents.LaunchReadiness.Enable.Unavailable";
    }

    public static IEnumerable<object[]> EnumDerivedKeyCases() => EnumDerivedKeys().Distinct().Select(key => new object[] { key });

    [Theory]
    [MemberData(nameof(EnumDerivedKeyCases))]
    public void Every_enum_derived_key_resolves_to_a_non_empty_english_whole_string(string key)
    {
        string? value = _resources.GetString(key, CultureInfo.InvariantCulture);
        value.ShouldNotBeNullOrWhiteSpace($"the English .resx is missing a whole string for '{key}' (UX-DR14 / Task 3)");
    }

    [Fact]
    public void Every_enum_derived_key_is_translated_in_french()
    {
        ResourceSet? french = _resources.GetResourceSet(CultureInfo.GetCultureInfo("fr"), createIfNotExists: true, tryParents: false);
        french.ShouldNotBeNull("the French satellite resources (AgentsResources.fr) must be built and discoverable");

        List<string> missing = EnumDerivedKeys()
            .Distinct()
            .Where(key => string.IsNullOrWhiteSpace(french!.GetString(key)))
            .ToList();

        missing.ShouldBeEmpty($"the French .resx is missing whole strings for: {string.Join(", ", missing)}");
    }

    [Theory]
    [InlineData("en", "prohibited", "Historical", "quotas", "budgets", "Provider/model limits")]
    [InlineData("fr", "interdite", "Historique", "quotas", "budgets", "fournisseur/modèle")]
    public void ProhibitedCostPosturesHaveHistoricalLabelsAndActionableMigrationGuidance(
        string culture, string prohibited, string historical, string quotas, string budgets, string limits)
    {
        var language = CultureInfo.GetCultureInfo(culture);
        string guidance = _resources.GetString("Agents.LaunchReadiness.Blocker.ProhibitedCostControlPosture", language).ShouldNotBeNull();
        guidance.ShouldContain(prohibited);
        guidance.ShouldContain(quotas);
        guidance.ShouldContain(budgets);
        guidance.ShouldContain(limits);
        foreach (string name in new[] { "ReportingOnlyMonitoring", "AcceptedLaunchRisk" })
        {
            _resources.GetString($"Agents.LaunchReadiness.CostPosture.{name}", language).ShouldNotBeNull()
                .ShouldContain(historical);
        }
    }

}
