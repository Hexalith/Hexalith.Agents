using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.Agent.Events;
using Hexalith.Agents.Contracts.Agent.Events.Rejections;

using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.Agents.Agent;

/// <summary>
/// Pure, replay-safe aggregate for the tenant-scoped governed Agent <c>hexa</c> (AD-2, AD-3). It owns identity
/// metadata, Agent Instructions, lifecycle, and configuration version — a distinct boundary from
/// <c>ProviderCatalog</c> and the future <c>AgentInteraction</c>. Static
/// <c>Handle(command, state, envelope) -&gt; DomainResult</c> methods (discovered by the EventStore client by
/// convention) decide success events, typed rejection events, or a deterministic no-op. The aggregate performs no
/// I/O, no provider/secret-store/Dapr access, and no wall-clock reads; actor identity comes from the envelope.
/// </summary>
/// <remarks>
/// <para>
/// <b>Authorization is transitional (AD-12):</b> until the full Agents authorization story lands, administration
/// is gated by a trusted, server-populated command-envelope extension (<c>actor:agentsAdmin</c>), patterned after
/// the Tenants <c>actor:globalAdmin</c> and Story 1.2's <c>actor:agentsProviderAdmin</c> extensions. Client-
/// provided reserved extensions must be stripped by the command entry point and never trusted here. Replace this
/// gate when the Agents authorization model exists.
/// </para>
/// <para>
/// <b>Activation is partial in V1:</b> the activation gate enforces only this story's required fields (display
/// name present; Agent Instructions present and valid). Later stories (1.4–1.7) add party-identity, provider/
/// model, response/approver, and content-safety gates onto this same aggregate by appending activation blockers
/// — never by reshaping these events.
/// </para>
/// <para>
/// <b>Sensitive content (AD-14):</b> the Agent Instructions text lives only on the create/update success events
/// and durable state. It never appears on a rejection (including activation-blocked and administration-denied),
/// the status view, logs, telemetry, or audit summaries. Content-bearing Agents events must adopt the EventStore
/// payload-protection/redaction conventions before production use (tracked by AD-14); this story keeps
/// instructions in plaintext within the durable event for local/dev only and invents no bespoke encryption here.
/// </para>
/// </remarks>
[EventStoreDomain("agent")]
public class AgentAggregate : EventStoreAggregate<AgentState>
{
    // SECURITY: server-populated only (patterned after Tenants' "actor:globalAdmin" and Story 1.2's
    // "actor:agentsProviderAdmin"). The command entry point strips client-provided reserved extensions and
    // repopulates this key from trusted claims only.
    private const string AgentAdminExtensionKey = AgentSetupTrustedExtensions.AgentAdministrator;

    // SECURITY: server-populated only, identical trust model to AgentAdminExtensionKey. The Parties
    // validation/provisioning runs in the Server orchestration (AD-3) and its verdict is fed back here through
    // this trusted extension. The command entry point strips any client-supplied value and repopulates it from
    // the orchestration's port result. A direct client command carries no trusted verdict, so it parses to
    // Unknown and is rejected — the aggregate's independent non-Valid rejection is the security guarantee (AC2).
    private const string PartyLinkValidationExtensionKey = AgentSetupTrustedExtensions.PartyLinkValidation;

    // SECURITY: server-populated only, identical trust model to the two keys above (Story 1.5). The ProviderCatalog
    // read + verdict computation runs in the Server orchestration (AD-3) and its verdict is fed back here through
    // this trusted extension. The command entry point strips any client-supplied value and repopulates it from the
    // orchestration's catalog read. A direct client command (e.g. a spoofed capability version) carries no trusted
    // verdict, so it parses to Unknown and is rejected — the aggregate makes no provider/catalog call at all, so no
    // bad selection is recorded and no provider SDK/credential path is reachable from the aggregate (AC2; AD-9).
    private const string ProviderSelectionValidationExtensionKey = AgentSetupTrustedExtensions.ProviderSelectionValidation;

    // SECURITY: server-populated only, identical trust model to the keys above (Story 1.6). The approver-policy
    // resolution (Parties / Tenants projection / Conversations facilitator) runs in the Server orchestration (AD-3)
    // and its aggregated verdict is fed back here through this trusted extension. The command entry point strips any
    // client-supplied value and repopulates it from the resolver's result. A direct ActivateAgent that did not
    // re-resolve carries no trusted verdict, so it parses to Unknown and a Confirmation-mode policy fails closed —
    // the aggregate makes no Parties/Tenants/Conversations call at all (AD-3; AC3).
    private const string ApproverPolicyValidationExtensionKey = AgentSetupTrustedExtensions.ApproverPolicyValidation;

    // SECURITY: server-populated only, identical trust model to the verdict keys above (Story 4.4). Whether the Agents
    // audit-evidence governance is resolved is computed in the Server orchestration from the
    // IAgentAuditGovernanceReadinessProvider port (AD-3) and fed back here through this trusted extension. The command
    // entry point strips any client-supplied value and repopulates it from the provider result. A direct-gateway
    // EnableProductionLikeGeneration that did not resolve audit governance carries no trusted flag, so it parses to
    // false and the launch-readiness gate fails closed with UnresolvedAuditGovernance (AD-12). The aggregate makes no
    // port/dependency call at all.
    private const string AuditGovernanceResolvedExtensionKey = AgentSetupTrustedExtensions.AuditGovernanceResolved;

    // The fail-safe placeholder returned in the `out` parameter when a Content Safety configuration is rejected, so the
    // value is never null. It is never emitted — a rejection carries no configuration — and its Unknown sentinels make
    // it incapable of satisfying the activation gate.
    private static readonly AgentContentSafetyConfiguration EmptyContentSafetyConfiguration =
        new(
            new AgentContentSafetyPolicy([], [], [], ContentSafetyFailureHandling.Unknown, ContentSafetyAuditTreatment.Unknown),
            null,
            null);

    // The fail-safe placeholder returned in the `out` parameter when a launch-readiness payload is rejected, so the
    // value is never null. It is never emitted — a rejection carries no readiness — and its empty lists / Unknown cost
    // posture / empty context reference make it incapable of satisfying the launch-readiness gate.
    private static readonly AgentLaunchReadiness EmptyLaunchReadiness =
        new([], [], CostControlPosture.Unknown, null, string.Empty);

    /// <summary>Handles creation (or idempotent re-creation) of the governed Agent record.</summary>
    /// <param name="command">The create command.</param>
    /// <param name="state">The current Agent state (null/never-created before the first creation).</param>
    /// <param name="envelope">The command envelope (carries the Agent id and the trusted authorization extension).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(CreateAgent command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(CreateAgent));
        }

        string tenantId = command.TenantId;
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return Invalid(agentId, "TenantId is required.");
        }

        if (!string.Equals(tenantId, envelope.TenantId, StringComparison.Ordinal))
        {
            return Invalid(agentId, "TenantId must match the command envelope tenant.");
        }

        string displayName = NormalizeRequiredText(command.DisplayName);
        string? description = NormalizeOptionalText(command.Description);
        string instructions = NormalizeRequiredText(command.Instructions);

        string? reason = AgentConfigurationPolicy.ValidateStorableInput(displayName, description, instructions);
        if (reason is not null)
        {
            return Invalid(agentId, reason);
        }

        if (state is { IsCreated: true })
        {
            // Exact-duplicate re-create is a deterministic no-op; a conflicting payload is rejected and never
            // mutates state silently.
            return CreateMatchesExisting(state, tenantId, displayName, description, instructions)
                ? AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion)
                : DomainResult.Rejection([new AgentAlreadyExistsRejection(agentId)]);
        }

        int instructionsVersion = AgentConfigurationPolicy.HasInstructions(instructions) ? 1 : 0;
        return AgentSetupDomainResult.Applied([
            new AgentCreated(
                agentId,
                tenantId,
                displayName,
                description,
                instructions,
                ConfigurationVersion: 1,
                instructionsVersion),
        ], configurationVersion: 1);
    }

    /// <summary>Handles a safe-metadata/instructions update of an existing Agent.</summary>
    /// <param name="command">The update command.</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope.</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(UpdateAgentConfiguration command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(UpdateAgentConfiguration));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        string displayName = NormalizeRequiredText(command.DisplayName);
        string? description = NormalizeOptionalText(command.Description);
        string instructions = NormalizeRequiredText(command.Instructions);

        string? reason = AgentConfigurationPolicy.ValidateStorableInput(displayName, description, instructions);
        if (reason is not null)
        {
            return Invalid(agentId, reason);
        }

        bool displayNameChanged = !string.Equals(state.DisplayName, displayName, StringComparison.Ordinal);
        bool descriptionChanged = !string.Equals(state.Description, description, StringComparison.Ordinal);
        bool instructionsChanged = !string.Equals(state.Instructions, instructions, StringComparison.Ordinal);

        // An update that changes nothing is a deterministic no-op.
        if (!displayNameChanged && !descriptionChanged && !instructionsChanged)
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        int instructionsVersion = instructionsChanged ? state.InstructionsVersion + 1 : state.InstructionsVersion;
        return AgentSetupDomainResult.Applied([
            new AgentConfigurationUpdated(
                agentId,
                displayName,
                description,
                instructions,
                instructionsChanged,
                ConfigurationVersion: state.ConfigurationVersion + 1,
                instructionsVersion),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles an activation request, re-evaluating this story's activation gates (AC2).</summary>
    /// <param name="command">The activate command.</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope.</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(ActivateAgent command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(ActivateAgent));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        if (!TryReadActivationExpectedConfigurationVersion(envelope, out int expectedConfigurationVersion))
        {
            return Invalid(agentId, "Activation expected configuration version is required and must be a canonical positive integer.");
        }

        if (expectedConfigurationVersion != state.ConfigurationVersion)
        {
            return DomainResult.Rejection([
                new AgentActivationConfigurationVersionMismatchRejection(
                    agentId,
                    expectedConfigurationVersion,
                    state.ConfigurationVersion),
            ]);
        }

        if (state.Lifecycle == AgentLifecycleStatus.Active)
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        // Reactivating a Disabled agent re-runs the same gates (AC2): activation is never a blind flip to active.
        // Party identity is a distinct readiness gate (1.4 AC4) — activation fails closed until a valid Party is linked.
        // Provider/model readiness is re-validated here (1.5 AC2 "or activate"): the activation orchestration re-reads
        // the catalog for the recorded (ProviderId, ModelId) and populates the trusted verdict; a direct activation
        // that did not re-validate carries no trusted verdict, so a present selection fails closed with
        // ProviderUnavailable until a genuinely-ready verdict clears it (AD-9, AD-12).
        // Response mode + approver policy are re-validated the same way (1.6 AC1, AC3): a Confirmation-mode agent with
        // a configured policy fails closed with ApproverPolicyUnresolvable unless the activation orchestration re-resolved
        // the sources and populated a trusted Valid verdict. Automatic mode needs no approver policy and is unaffected.
        // Content safety is the final Epic 1 activation gate (1.7 AC2, AC4): unlike the provider/approver gates it needs
        // NO trusted verdict — an empty/invalid policy is rejected at configuration time, so a non-null ContentSafety is
        // exactly a valid active policy and the gate is a pure state check read straight from rehydrated state. It
        // therefore cannot be bypassed by a direct-gateway ActivateAgent (there is no verdict to omit or forge).
        IReadOnlyList<AgentActivationBlocker> blockers =
            AgentConfigurationPolicy.ComputeActivationBlockers(
                state.DisplayName,
                state.Instructions,
                state.PartyId is not null,
                hasProviderSelection: state.ProviderId is not null,
                selectedProviderReady: ReadProviderSelectionValidation(envelope) == ProviderSelectionValidationStatus.Valid,
                responseMode: state.ResponseMode,
                hasApproverPolicy: state.ApproverPolicySources is { Count: > 0 },
                approverPolicyResolved: ReadApproverPolicyValidation(envelope) == ApproverPolicyValidationStatus.Valid,
                hasContentSafetyPolicy: state.ContentSafety is not null);
        return blockers.Count > 0
            ? DomainResult.Rejection([new AgentActivationBlockedRejection(agentId, blockers)])
            : AgentSetupDomainResult.Applied([
                new AgentActivated(agentId) { ConfigurationVersion = state.ConfigurationVersion + 1 },
            ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles disabling an existing Agent while preserving configuration content and history (AC3).</summary>
    /// <param name="command">The disable command.</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope.</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(DisableAgent command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(DisableAgent));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        return state.Lifecycle == AgentLifecycleStatus.Disabled
            ? AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion)
            : AgentSetupDomainResult.Applied([
                new AgentDisabled(agentId) { ConfigurationVersion = state.ConfigurationVersion + 1 },
            ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles linking the Agent's single active Party identity (AC1, AC2, AC3; FR-2).</summary>
    /// <param name="command">The link command (carries only the stable <c>PartyId</c>).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization and Parties-validation extensions).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(LinkAgentPartyIdentity command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(LinkAgentPartyIdentity));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // AC2 fail-closed: anything other than a trusted Valid verdict (missing/disabled/ambiguous/unavailable/
        // unauthorized — or an absent/unparseable verdict from a direct-gateway call) rejects the link and changes
        // no state. The Parties dependency is never called from here (AD-3); the verdict is plain trusted data.
        PartyLinkValidationStatus validation = ReadPartyLinkValidation(envelope, command.PartyId);
        if (validation != PartyLinkValidationStatus.Valid)
        {
            return DomainResult.Rejection([new AgentPartyIdentityLinkRejected(agentId, validation)]);
        }

        // Re-asserting the same id is a deterministic no-op (AD-13). The first linked identity is immutable.
        if (string.Equals(state.PartyId, command.PartyId, StringComparison.Ordinal))
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        if (state.PartyId is not null)
        {
            return DomainResult.Rejection([new AgentPartyIdentityAlreadyLinkedRejection(agentId, command.PartyId)]);
        }

        // Linking is a configuration change → bump ConfigurationVersion (AD-4 snapshot). Lifecycle is unchanged:
        // a linked Party clears MissingPartyIdentity but does not auto-activate (Story 1.3 lifecycle invariant).
        return AgentSetupDomainResult.Applied([
            new AgentPartyIdentityLinked(agentId, command.PartyId, state.ConfigurationVersion + 1),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Refuses a retired replacement and preserves the exact same-identity no-op (AC2, AC3; FR-2).</summary>
    /// <param name="command">The replace command (carries only the stable <c>PartyId</c>).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization and Parties-validation extensions).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(ReplaceAgentPartyIdentity command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(ReplaceAgentPartyIdentity));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // AC2 fail-closed: the same trusted-verdict gate applies to a replacement.
        PartyLinkValidationStatus validation = ReadPartyLinkValidation(envelope, command.PartyId);
        if (validation != PartyLinkValidationStatus.Valid)
        {
            return DomainResult.Rejection([new AgentPartyIdentityLinkRejected(agentId, validation)]);
        }

        // Re-asserting the already-linked id is a deterministic no-op (AD-13).
        if (string.Equals(state.PartyId, command.PartyId, StringComparison.Ordinal))
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        return Invalid(agentId, "Agent Party identity is immutable; replacement is retired.");
    }

    /// <summary>Handles selecting an enabled Provider/model from the governed catalog for the Agent (AC1, AC2, AC3; FR-5).</summary>
    /// <param name="command">The selection command (carries only the safe ids + captured capability version).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization and provider-validation extensions).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(SelectAgentProviderModel command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(SelectAgentProviderModel));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // AC2 fail-closed: anything other than a trusted Valid verdict (disabled/missing/not-configured/not-text-gen/
        // missing-metadata/unauthorized/unavailable — or an absent/unparseable verdict from a direct-gateway call)
        // rejects the selection and changes no state. The catalog/provider is never reached from here (AD-3, AD-9);
        // the verdict is plain trusted data — so no provider SDK call or credential access occurs on this path.
        ProviderSelectionValidationStatus validation = ReadProviderSelectionValidation(envelope);
        if (validation != ProviderSelectionValidationStatus.Valid)
        {
            return DomainResult.Rejection([new AgentProviderModelSelectionRejected(agentId, validation)]);
        }

        // Valid verdict, idempotent re-select: re-asserting the same provider/model/version is a deterministic no-op
        // (AD-13) — no duplicate event, no version bump.
        if (string.Equals(state.ProviderId, command.ProviderId, StringComparison.Ordinal)
            && string.Equals(state.ModelId, command.ModelId, StringComparison.Ordinal)
            && state.ProviderCapabilityVersion == command.ProviderCapabilityVersion)
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        // Valid verdict, new/changed selection: selecting/changing the provider is a configuration change → bump
        // ConfigurationVersion (needed for the AD-4 interaction snapshot in Epic 2). A changed selection
        // deterministically overwrites the single recorded selection; prior events are append-only and never
        // rewritten (AC3). Lifecycle is unchanged (Story 1.3 invariant) — readiness is surfaced through the blocker.
        return AgentSetupDomainResult.Applied([
            new AgentProviderModelSelected(
                agentId,
                command.ProviderId,
                command.ModelId,
                command.ProviderCapabilityVersion,
                state.ConfigurationVersion + 1),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles choosing the Agent's Response Mode (AC1; FR-6).</summary>
    /// <param name="command">The response-mode command (carries only the safe mode choice).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization extension).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(ConfigureAgentResponseMode command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(ConfigureAgentResponseMode));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // The Unknown sentinel is the "not-yet-configured" marker — it can never be chosen as a mode (AC1).
        if (command.Mode == AgentResponseMode.Unknown)
        {
            return Invalid(agentId, "Response mode must be Automatic or Confirmation.");
        }

        // Re-asserting the recorded mode is a deterministic no-op (AD-13) — no duplicate event, no version bump.
        if (state.ResponseMode == command.Mode)
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        // Choosing/changing the mode is a configuration change → bump ConfigurationVersion (AD-4 snapshot). Lifecycle
        // is unchanged (Story 1.3 invariant) and the change applies only to future Agent Calls (AC1).
        return AgentSetupDomainResult.Applied([
            new AgentResponseModeConfigured(agentId, command.Mode, state.ConfigurationVersion + 1),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles configuring the Agent's Approver Policy for Confirmation mode (AC2, AC4; FR-7).</summary>
    /// <param name="command">The approver-policy command (carries only the safe policy value).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization extension).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(ConfigureAgentApproverPolicy command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(ConfigureAgentApproverPolicy));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // Structural validation only — storing the policy NEVER reads Parties/Tenants/Conversations (AD-3); resolving
        // the sources against dependencies is the activation-readiness concern (the trusted verdict at activation).
        // The reason is a safe classification and never echoes a configured value (AD-14).
        string? reason = ValidateAndNormalizeApproverPolicy(command.Policy, out AgentApproverPolicy normalized);
        if (reason is not null)
        {
            return Invalid(agentId, reason);
        }

        // Re-asserting an equal policy (same ordered sources + disclosure) is a deterministic no-op (AD-13).
        if (state.ApproverPolicySources is not null
            && state.ApproverPolicyDisclosure == normalized.DisclosureCategory
            && state.ApproverPolicySources.SequenceEqual(normalized.Sources))
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        // A genuine policy change bumps both the policy version (AC4) and the configuration version (AD-4). Lifecycle
        // is unchanged; prior events are append-only and never rewritten, so the change is future-only (AC4).
        return AgentSetupDomainResult.Applied([
            new AgentApproverPolicyConfigured(
                agentId,
                normalized,
                state.ApproverPolicyVersion + 1,
                state.ConfigurationVersion + 1),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles defining the Agent's Content Safety Policy — the final Epic 1 activation gate (AC1, AC3; FR-26).</summary>
    /// <param name="command">The content-safety command (carries only the safe configuration value).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization extension; no dependency verdict).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(ConfigureAgentContentSafetyPolicy command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(ConfigureAgentContentSafetyPolicy));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // Structural validation + normalization only — content-safety configuration reads NO sibling module (AD-3):
        // it is self-contained Agent state, so there is no external dependency to resolve and no trusted verdict. The
        // reason is a safe classification and never echoes a configured value (AD-14).
        string? reason = ValidateAndNormalizeContentSafety(command.Configuration, out AgentContentSafetyConfiguration normalized);
        if (reason is not null)
        {
            return Invalid(agentId, reason);
        }

        // Re-asserting an equal configuration (active policy + both mode overrides equal by value) is a deterministic
        // no-op (AD-13). Record value-equality does not deep-compare the string-list members, so they are compared
        // element-wise explicitly (mirroring the approver-policy SequenceEqual idempotency check).
        if (state.ContentSafety is not null && ContentSafetyConfigurationsEqual(state.ContentSafety, normalized))
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        // A genuine change bumps both the content-safety policy version (AC1) and the configuration version (AD-4).
        // Lifecycle is unchanged; prior events are append-only and never rewritten, so the change is future-only (AC1).
        return AgentSetupDomainResult.Applied([
            new AgentContentSafetyPolicyConfigured(
                agentId,
                normalized,
                state.ContentSafetyPolicyVersion + 1,
                state.ConfigurationVersion + 1),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles recording the Agent's launch-readiness decision (Story 4.4 AC1, AC2, AC3; FR-28).</summary>
    /// <param name="command">The record-readiness command (carries only the safe readiness value).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization extension; no dependency verdict).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(RecordAgentLaunchReadiness command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(RecordAgentLaunchReadiness));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // Current cost-policy validation + structural normalization — launch-readiness values are self-contained Agent state (AD-3):
        // there is no external dependency to resolve and no trusted verdict. The reason is a safe classification and
        // never echoes a configured value (AD-14).
        string? reason = ValidateAndNormalizeLaunchReadiness(command.Readiness, out AgentLaunchReadiness normalized);
        if (reason is not null)
        {
            return DomainResult.Rejection([new AgentLaunchReadinessRejection(agentId, reason)]);
        }

        // Re-asserting an equal readiness (metrics + latency targets + cost posture + note + context reference equal by
        // value) is a deterministic no-op (AD-13). Record value-equality does not deep-compare the IReadOnlyList<>
        // members, so the lists are compared element-wise explicitly (mirroring ContentSafetyConfigurationsEqual).
        if (state.LaunchReadiness is not null && LaunchReadinessEqual(state.LaunchReadiness, normalized))
        {
            return AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion);
        }

        // A genuine change bumps both the launch-readiness version (AC1) and the configuration version (AD-4) so future
        // AgentInteraction snapshots pick up the new posture. Lifecycle is unchanged; prior events are append-only and
        // never rewritten, so the change is future-only (AC1).
        return AgentSetupDomainResult.Applied([
            new AgentLaunchReadinessRecorded(
                agentId,
                normalized,
                state.LaunchReadinessVersion + 1,
                state.ConfigurationVersion + 1),
        ], state.ConfigurationVersion + 1);
    }

    /// <summary>Handles enabling production-like generation behind the launch-readiness gate (Story 4.4 AC1, AC4; FR-28).</summary>
    /// <param name="command">The enable command (no payload; the gate reads recorded state).</param>
    /// <param name="state">The current Agent state.</param>
    /// <param name="envelope">The command envelope (carries the trusted authorization + audit-governance extensions).</param>
    /// <returns>The domain result.</returns>
    public static DomainResult Handle(EnableProductionLikeGeneration command, AgentState? state, CommandEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(envelope);
        string agentId = envelope.AggregateId;

        if (!IsAgentAdmin(envelope))
        {
            return Denied(agentId, envelope, nameof(EnableProductionLikeGeneration));
        }

        if (state is null || !state.IsCreated)
        {
            return DomainResult.Rejection([new AgentNotFoundRejection(agentId)]);
        }

        // The launch-readiness gate is a pure state check (AD-3): content safety, the in-force context policy, launch
        // metrics, per-mode latency targets, and cost posture are read straight from recorded Agent state (the
        // historical readiness is retained but must still satisfy current policy). The only externally-resolved
        // input — whether the Agents audit-evidence governance is resolved — is fed back through the trusted
        // server-populated extension; a direct-gateway enable that did not resolve it carries no trusted flag, parses
        // to false, and fails closed with UnresolvedAuditGovernance, so generation stays disabled (AC4; AD-12).
        IReadOnlyList<AgentLaunchReadinessBlocker> blockers =
            AgentLaunchReadinessPolicy.ComputeLaunchReadinessBlockers(
                hasContentSafetyPolicy: state.ContentSafety is not null,
                hasContextPolicy: !string.IsNullOrWhiteSpace(state.LaunchReadiness?.ContextPolicyReference),
                readiness: state.LaunchReadiness,
                auditGovernanceResolved: ReadAuditGovernanceResolved(envelope));
        if (blockers.Count > 0)
        {
            return DomainResult.Rejection([new AgentProductionLikeGenerationBlockedRejection(agentId, blockers)]);
        }

        // FR-34 also applies to a retry after historical enablement.
        return state.ProductionLikeGenerationEnabled
            ? AgentSetupDomainResult.AlreadyApplied(state.ConfigurationVersion)
            : AgentSetupDomainResult.Applied(
                [new AgentProductionLikeGenerationEnabled(agentId, state.ConfigurationVersion + 1)],
                state.ConfigurationVersion + 1);
    }

    private static bool IsAgentAdmin(CommandEnvelope envelope)
        => envelope.Extensions?.TryGetValue(AgentAdminExtensionKey, out string? value) == true
            && string.Equals(value, "true", StringComparison.Ordinal);

    // Reads the trusted, server-populated Parties-validation verdict from the envelope extension. Fails closed to
    // Unknown when the key is absent, or when its value is not an exact, case-sensitive PartyLinkValidationStatus
    // *name* (AC2). Numeric/aliased forms (e.g. "1", which Enum.TryParse would otherwise resolve to Valid) are
    // rejected on purpose: the verdict is contractually serialized by name ([JsonStringEnumConverter]), and this
    // gate is kept as strict as the "true"-only Agents-admin check so a surprising value can never become Valid.
    private static PartyLinkValidationStatus ReadPartyLinkValidation(CommandEnvelope envelope, string? partyId)
    {
        if (envelope.Extensions?.TryGetValue(PartyLinkValidationExtensionKey, out string? value) != true
            || !Enum.TryParse(value, ignoreCase: false, out PartyLinkValidationStatus status)
            || !string.Equals(Enum.GetName(status), value, StringComparison.Ordinal))
        {
            return PartyLinkValidationStatus.Unknown;
        }

        return status == PartyLinkValidationStatus.Valid && string.IsNullOrWhiteSpace(partyId)
            ? PartyLinkValidationStatus.Unavailable
            : status;
    }

    // Reads the trusted, server-populated provider-readiness verdict from the envelope extension. Fails closed to
    // Unknown when the key is absent, or when its value is not an exact, case-sensitive ProviderSelectionValidationStatus
    // *name* (AC2) — identical hardening to ReadPartyLinkValidation, so numeric/aliased/cased input (e.g. "1", "valid",
    // " Valid") can never become Valid and bypass catalog validation.
    private static ProviderSelectionValidationStatus ReadProviderSelectionValidation(CommandEnvelope envelope)
        => envelope.Extensions?.TryGetValue(ProviderSelectionValidationExtensionKey, out string? value) == true
            && Enum.TryParse(value, ignoreCase: false, out ProviderSelectionValidationStatus status)
            && string.Equals(Enum.GetName(status), value, StringComparison.Ordinal)
                ? status
                : ProviderSelectionValidationStatus.Unknown;

    // Reads the trusted, server-populated approver-policy verdict from the envelope extension. Fails closed to
    // Unknown when the key is absent, or when its value is not an exact, case-sensitive ApproverPolicyValidationStatus
    // *name* (AC3) — identical hardening to the party/provider verdict reads, so numeric/aliased/cased input
    // (e.g. "1", "valid", " Valid") can never become Valid and bypass approver-policy resolution.
    private static ApproverPolicyValidationStatus ReadApproverPolicyValidation(CommandEnvelope envelope)
        => envelope.Extensions?.TryGetValue(ApproverPolicyValidationExtensionKey, out string? value) == true
            && Enum.TryParse(value, ignoreCase: false, out ApproverPolicyValidationStatus status)
            && string.Equals(Enum.GetName(status), value, StringComparison.Ordinal)
                ? status
                : ApproverPolicyValidationStatus.Unknown;

    private static bool TryReadActivationExpectedConfigurationVersion(
        CommandEnvelope envelope,
        out int expectedConfigurationVersion)
    {
        expectedConfigurationVersion = 0;
        return envelope.Extensions?.TryGetValue(
                AgentSetupTrustedExtensions.ActivationExpectedConfigurationVersion,
                out string? value) == true
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out expectedConfigurationVersion)
            && expectedConfigurationVersion > 0
            && string.Equals(
                expectedConfigurationVersion.ToString(CultureInfo.InvariantCulture),
                value,
                StringComparison.Ordinal);
    }

    // Reads the trusted, server-populated audit-governance-resolved flag from the envelope extension (Story 4.4). Fails
    // closed to false when the key is absent or its value is not the exact, case-sensitive "true" — identical hardening
    // to the IsAgentAdmin check, so a surprising value can never resolve audit governance. The aggregate never reads the
    // IAgentAuditGovernanceReadinessProvider port itself (AD-3); the Server orchestration resolves it and repopulates
    // this key from trusted state.
    private static bool ReadAuditGovernanceResolved(CommandEnvelope envelope)
        => envelope.Extensions?.TryGetValue(AuditGovernanceResolvedExtensionKey, out string? value) == true
            && string.Equals(value, "true", StringComparison.Ordinal);

    // Structurally validates and normalizes a configured Approver Policy (Story 1.6 AC2). Each source's shape must
    // match its kind; the disclosure category must be specified; duplicate sources are rejected. An EMPTY source
    // list is structurally storable (it just won't satisfy Confirmation-mode readiness). Normalization nulls blank
    // PartyId/TenantRole fields and strips the fields that do not belong to a kind, so the recorded policy and the
    // idempotency comparison are stable. Returns a safe rejection reason (never echoing a configured value), or
    // <see langword="null"/> when storable (with the normalized policy in <paramref name="normalized"/>).
    private static string? ValidateAndNormalizeApproverPolicy(AgentApproverPolicy? policy, out AgentApproverPolicy normalized)
    {
        normalized = policy ?? new AgentApproverPolicy([], ApproverPolicyBasisDisclosure.Unknown);
        if (policy is null)
        {
            return "Approver policy is required.";
        }

        if (policy.DisclosureCategory == ApproverPolicyBasisDisclosure.Unknown
            || !Enum.IsDefined(policy.DisclosureCategory))
        {
            return "Approver policy disclosure category must be specified.";
        }

        IReadOnlyList<ApproverPolicySource> sources = policy.Sources ?? [];
        var normalizedSources = new List<ApproverPolicySource>(sources.Count);
        var seen = new HashSet<ApproverPolicySource>();
        foreach (ApproverPolicySource source in sources)
        {
            string? partyId = NormalizeOptionalText(source.PartyId);
            string? tenantRole = NormalizeOptionalText(source.TenantRole);
            switch (source.Kind)
            {
                case ApproverPolicySourceKind.Caller:
                    return "Caller is a retired approver source.";
                case ApproverPolicySourceKind.ConversationOwner:
                    if (partyId is not null || tenantRole is not null)
                    {
                        return "ConversationOwner approver sources must not carry a PartyId or TenantRole.";
                    }

                    break;
                case ApproverPolicySourceKind.PredefinedParty:
                    if (partyId is null || tenantRole is not null)
                    {
                        return "A PredefinedParty approver source requires a PartyId and no TenantRole.";
                    }

                    break;
                case ApproverPolicySourceKind.TenantRole:
                    if (tenantRole is null || partyId is not null)
                    {
                        return "A TenantRole approver source requires a TenantRole and no PartyId.";
                    }

                    break;
                default:
                    return "Approver source kind must be specified.";
            }

            var normalizedSource = new ApproverPolicySource(source.Kind, partyId, tenantRole);
            if (!seen.Add(normalizedSource))
            {
                return "Approver policy sources must not contain duplicates.";
            }

            normalizedSources.Add(normalizedSource);
        }

        normalized = new AgentApproverPolicy(normalizedSources, policy.DisclosureCategory);
        return null;
    }

    // Structurally validates and normalizes a Content Safety configuration (Story 1.7 AC1, AC3). The active policy is
    // required and must itself be valid; each configured mode override (if present) must independently be a valid
    // policy. Storing reads no sibling module (AD-3) — there is no dependency to resolve and no verdict. Returns a safe
    // rejection reason (never echoing a configured value, AD-14), or null when storable (with the normalized
    // configuration in <paramref name="normalized"/>).
    private static string? ValidateAndNormalizeContentSafety(
        AgentContentSafetyConfiguration? config,
        out AgentContentSafetyConfiguration normalized)
    {
        normalized = config ?? EmptyContentSafetyConfiguration;
        if (config is null)
        {
            return "Content safety configuration is required.";
        }

        if (config.ActivePolicy is null)
        {
            return "An active content safety policy is required.";
        }

        string? activeReason = ValidateAndNormalizePolicy(config.ActivePolicy, out AgentContentSafetyPolicy normalizedActive);
        if (activeReason is not null)
        {
            return activeReason;
        }

        AgentContentSafetyPolicy? normalizedAutomatic = null;
        if (config.AutomaticModePolicy is not null)
        {
            string? automaticReason = ValidateAndNormalizePolicy(config.AutomaticModePolicy, out AgentContentSafetyPolicy normalizedMode);
            if (automaticReason is not null)
            {
                return automaticReason;
            }

            normalizedAutomatic = normalizedMode;
        }

        AgentContentSafetyPolicy? normalizedConfirmation = null;
        if (config.ConfirmationModePolicy is not null)
        {
            string? confirmationReason = ValidateAndNormalizePolicy(config.ConfirmationModePolicy, out AgentContentSafetyPolicy normalizedMode);
            if (confirmationReason is not null)
            {
                return confirmationReason;
            }

            normalizedConfirmation = normalizedMode;
        }

        normalized = new AgentContentSafetyConfiguration(normalizedActive, normalizedAutomatic, normalizedConfirmation);
        return null;
    }

    // Validates and normalizes a single Content Safety Policy (Story 1.7 AC1). Both governance enums must be specified
    // (the Unknown sentinel is the fail-safe and can never be configured); the descriptor/category lists are trimmed,
    // blank-dropped, and ordinally de-duplicated; and after normalization the policy must define at least one prompt
    // constraint or output category, so an empty policy can never satisfy the activation gate. The reason is a safe
    // classification and never echoes a configured value (AD-14).
    private static string? ValidateAndNormalizePolicy(AgentContentSafetyPolicy policy, out AgentContentSafetyPolicy normalized)
    {
        normalized = policy;
        if (policy.FailureHandling == ContentSafetyFailureHandling.Unknown)
        {
            return "Content safety failure handling must be specified.";
        }

        if (policy.AuditTreatment == ContentSafetyAuditTreatment.Unknown)
        {
            return "Content safety audit treatment must be specified.";
        }

        IReadOnlyList<string> promptConstraints = NormalizeSafetyList(policy.PromptConstraints);
        IReadOnlyList<string> blockedCategories = NormalizeSafetyList(policy.BlockedOutputCategories);
        IReadOnlyList<string> restrictedCategories = NormalizeSafetyList(policy.RestrictedOutputCategories);

        if (promptConstraints.Count == 0 && blockedCategories.Count == 0 && restrictedCategories.Count == 0)
        {
            return "A content safety policy must define at least one prompt constraint or output category.";
        }

        normalized = new AgentContentSafetyPolicy(
            promptConstraints,
            blockedCategories,
            restrictedCategories,
            policy.FailureHandling,
            policy.AuditTreatment);
        return null;
    }

    // Trims each entry, drops null/blank entries, and ordinally de-duplicates. The existing NormalizeOptionalText only
    // maps blank→null and does NOT trim a non-blank value, so trimming is done explicitly here before storing/comparing.
    private static IReadOnlyList<string> NormalizeSafetyList(IReadOnlyList<string>? values)
    {
        if (values is null || values.Count == 0)
        {
            return [];
        }

        var normalized = new List<string>(values.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string? value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            string trimmed = value.Trim();
            if (seen.Add(trimmed))
            {
                normalized.Add(trimmed);
            }
        }

        return normalized;
    }

    // By-value equality of two normalized configurations: the active policy and both mode overrides must match
    // (matching null/non-null overrides + equal enums + sequence-equal string lists). Used for the idempotent-no-op
    // check (AD-13) since record value-equality does not deep-compare the IReadOnlyList<string> members.
    private static bool ContentSafetyConfigurationsEqual(AgentContentSafetyConfiguration a, AgentContentSafetyConfiguration b)
        => ContentSafetyPoliciesEqual(a.ActivePolicy, b.ActivePolicy)
            && ContentSafetyPoliciesEqual(a.AutomaticModePolicy, b.AutomaticModePolicy)
            && ContentSafetyPoliciesEqual(a.ConfirmationModePolicy, b.ConfirmationModePolicy);

    private static bool ContentSafetyPoliciesEqual(AgentContentSafetyPolicy? a, AgentContentSafetyPolicy? b)
    {
        if (a is null || b is null)
        {
            return a is null && b is null;
        }

        return a.FailureHandling == b.FailureHandling
            && a.AuditTreatment == b.AuditTreatment
            && a.PromptConstraints.SequenceEqual(b.PromptConstraints, StringComparer.Ordinal)
            && a.BlockedOutputCategories.SequenceEqual(b.BlockedOutputCategories, StringComparer.Ordinal)
            && a.RestrictedOutputCategories.SequenceEqual(b.RestrictedOutputCategories, StringComparer.Ordinal);
    }

    // Validates current cost policy and normalizes a launch-readiness payload (Story 4.4 AC2, AC3). Beyond the
    // permitted cost posture, recording checks well-formedness — presence/completeness of the gate inputs (at least one
    // metric, both per-mode latency targets, a context-policy reference) is the launch-readiness gate's concern, not recording's. Each PRESENT metric must be
    // complete (a concrete classification + all five governance descriptors); each PRESENT latency target must name a
    // concrete mode with a positive target and a mode may appear at most once; the cost posture must be explicitly
    // recorded (AC3). Storing reads no sibling module (AD-3). Returns a safe rejection reason (never echoing a
    // configured value, AD-14), or null when storable (with the normalized readiness in <paramref name="normalized"/>).
    private static string? ValidateAndNormalizeLaunchReadiness(
        AgentLaunchReadiness? readiness,
        out AgentLaunchReadiness normalized)
    {
        normalized = readiness ?? EmptyLaunchReadiness;
        if (readiness is null)
        {
            return "Launch readiness is required.";
        }

        // Check current cost policy before normalizing descriptors or considering equality with historical state.
        if (AgentLaunchReadinessPolicy.GetCostPostureBlocker(readiness.CostPosture) is { } costBlocker)
        {
            return costBlocker == AgentLaunchReadinessBlocker.ProhibitedCostControlPosture
                ? "The cost-control posture is prohibited. Record quotas, budgets, or Provider/model limits instead."
                : "A recognized cost-control posture must be specified.";
        }

        IReadOnlyList<LaunchMetricDefinition> sourceMetrics = readiness.Metrics ?? [];
        var normalizedMetrics = new List<LaunchMetricDefinition>(sourceMetrics.Count);
        foreach (LaunchMetricDefinition metric in sourceMetrics)
        {
            if (metric is null)
            {
                return "A launch metric definition is required.";
            }

            if (!AgentLaunchReadinessPolicy.IsMetricClassificationValid(metric.Classification))
            {
                return "Each launch metric must specify a classification.";
            }

            string? metricId = NormalizeOptionalText(metric.MetricId);
            string? numerator = NormalizeOptionalText(metric.Numerator);
            string? denominator = NormalizeOptionalText(metric.Denominator);
            string? window = NormalizeOptionalText(metric.MeasurementWindow);
            string? cohort = NormalizeOptionalText(metric.LaunchCohort);
            if (metricId is null || numerator is null || denominator is null || window is null || cohort is null)
            {
                return "Each launch metric must define a metric id, numerator, denominator, measurement window, and launch cohort.";
            }

            normalizedMetrics.Add(new LaunchMetricDefinition(
                metricId.Trim(),
                metric.Classification,
                numerator.Trim(),
                denominator.Trim(),
                metric.Target,
                window.Trim(),
                cohort.Trim()));
        }

        IReadOnlyList<ResponseModeLatencyTarget> sourceTargets = readiness.LatencyTargets ?? [];
        var normalizedTargets = new List<ResponseModeLatencyTarget>(sourceTargets.Count);
        var seenModes = new HashSet<AgentResponseMode>();
        foreach (ResponseModeLatencyTarget target in sourceTargets)
        {
            if (target is null)
            {
                return "A latency target is required.";
            }

            if (target.Mode is not (AgentResponseMode.Automatic or AgentResponseMode.Confirmation))
            {
                return "Each latency target must specify a response mode.";
            }

            if (target.TargetMilliseconds <= 0)
            {
                return "Each latency target must specify a positive target in milliseconds.";
            }

            if (!seenModes.Add(target.Mode))
            {
                return "Latency targets must not contain duplicate response modes.";
            }

            normalizedTargets.Add(target);
        }

        string? costNote = NormalizeOptionalText(readiness.CostPostureNote);
        string contextReference = NormalizeRequiredText(readiness.ContextPolicyReference).Trim();

        normalized = new AgentLaunchReadiness(
            normalizedMetrics,
            normalizedTargets,
            readiness.CostPosture,
            costNote,
            contextReference);
        return null;
    }

    // By-value equality of two normalized launch-readiness values: cost posture + optional note + context reference
    // equal, and the metric/latency lists sequence-equal. Used for the idempotent-no-op check (AD-13). Record
    // value-equality does not deep-compare the IReadOnlyList<> members, so they are compared element-wise; the list
    // element records (LaunchMetricDefinition / ResponseModeLatencyTarget) carry only scalar/string members, so the
    // default record equality used by SequenceEqual compares them correctly element-by-element.
    private static bool LaunchReadinessEqual(AgentLaunchReadiness a, AgentLaunchReadiness b)
        => a.CostPosture == b.CostPosture
            && string.Equals(a.CostPostureNote, b.CostPostureNote, StringComparison.Ordinal)
            && string.Equals(a.ContextPolicyReference, b.ContextPolicyReference, StringComparison.Ordinal)
            && a.Metrics.SequenceEqual(b.Metrics)
            && a.LatencyTargets.SequenceEqual(b.LatencyTargets);

    private static DomainResult Denied(string agentId, CommandEnvelope envelope, string commandName)
        => DomainResult.Rejection([new AgentAdministrationDeniedRejection(agentId, envelope.UserId, commandName)]);

    private static DomainResult Invalid(string agentId, string reason)
        => DomainResult.Rejection([new InvalidAgentConfigurationRejection(agentId, reason)]);

    private static bool CreateMatchesExisting(
        AgentState existing,
        string tenantId,
        string displayName,
        string? description,
        string instructions)
        => string.Equals(existing.TenantId, tenantId, StringComparison.Ordinal)
            && string.Equals(existing.DisplayName, displayName, StringComparison.Ordinal)
            && string.Equals(existing.Description, description, StringComparison.Ordinal)
            && string.Equals(existing.Instructions, instructions, StringComparison.Ordinal);

    private static string NormalizeRequiredText(string? value) => value ?? string.Empty;

    private static string? NormalizeOptionalText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value;
}
