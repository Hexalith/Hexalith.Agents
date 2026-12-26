using Hexalith.Agents.Contracts.ConversationAgentState.Commands;
using Hexalith.Agents.Contracts.AgentInteraction.Commands;
using Hexalith.Agents.Contracts.Security;
using System.Globalization;
using System.Security.Claims;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.Agent.Commands;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.Agents.EventStore;

internal sealed class AgentsTrustedCommandExtensionPolicy(string agentsAppId, IAgentsTrustedCommandProofReader? proofReader = null) : ITrustedCommandExtensionPolicy
{
    private const string AgentDomain = "agent";
    private const string ProviderCatalogDomain = "provider-catalog";
    private const string TenantProviderEnablementDomain = "tenant-provider-enablement";
    private const string DaprCallerAppIdClaim = "dapr_caller_app_id";
    private const string HostTrustMetadataPrefix = "trust:";

    private static readonly HashSet<string> _setupCommandTypes =
    [
        nameof(CreateAgent),
        nameof(UpdateAgentConfiguration),
        nameof(ConfigureAgentResponseMode),
        nameof(ActivateAgent),
        nameof(DisableAgent),
    ];

    private static bool IsInteractionCommand(string domain, string commandType)
        => domain == ConversationAgentStateIdentity.Domain && commandType is nameof(RegisterInteractionPermit) or nameof(AcknowledgeInteractionCreation)
            or nameof(AcquireConversationEffectLease) or nameof(CommitConversationEffect) or nameof(SettleConversationEffectLease) or nameof(CancelConversationEffectLease) or nameof(EnterConversationDeletionClosing)
            || domain == "agent-interaction" && commandType is nameof(CreatePermittedAgentInteraction) or nameof(RecordAutomaticInteractionStep);

    private readonly string _agentsAppId = agentsAppId;

    internal string AgentsAppId => _agentsAppId;

    public bool Claims(string domain, string commandType, string key)
        => (IsInteractionCommand(domain, commandType) && (commandType == nameof(EnterConversationDeletionClosing)
                ? key == ConversationAgentStateIdentity.DeletionAuthority : key == ConversationAgentStateIdentity.WorkflowAuthority))
            || (IsHostTrustMetadata(key) && IsGovernedCommand(domain, commandType))
            || (string.Equals(domain, ProviderCatalogDomain, StringComparison.Ordinal)
            && ((commandType is (nameof(CreateProviderModelEntry) or nameof(UpdateProviderModelEntry)
                    or nameof(EnableProviderModelEntry) or nameof(DisableProviderModelEntry))
                && string.Equals(key, "actor:agentsProviderAdmin", StringComparison.Ordinal))
                || (commandType is (nameof(CreateProviderModelEntry) or nameof(UpdateProviderModelEntry))
                    && (string.Equals(key, AgentSetupTrustedExtensions.ProviderConfigurationObservation, StringComparison.Ordinal)
                        || string.Equals(key, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, StringComparison.Ordinal)))))
            || string.Equals(domain, TenantProviderEnablementDomain, StringComparison.Ordinal)
            && ((string.Equals(commandType, nameof(SetTenantProviderModelEnablement), StringComparison.Ordinal)
                    && string.Equals(key, "actor:platformOperator", StringComparison.Ordinal))
                || (string.Equals(commandType, nameof(DecideProviderDataHandling), StringComparison.Ordinal)
                    && string.Equals(key, "actor:tenantAgentAdministrator", StringComparison.Ordinal)))
            || string.Equals(domain, AgentDomain, StringComparison.Ordinal)
            && _setupCommandTypes.Contains(commandType)
            && (string.Equals(key, AgentSetupTrustedExtensions.AgentAdministrator, StringComparison.Ordinal)
                || (string.Equals(commandType, nameof(ActivateAgent), StringComparison.Ordinal)
                    && (string.Equals(key, AgentSetupTrustedExtensions.ProviderSelectionValidation, StringComparison.Ordinal)
                        || string.Equals(key, AgentSetupTrustedExtensions.ApproverPolicyValidation, StringComparison.Ordinal)
                        || string.Equals(key, AgentSetupTrustedExtensions.ActivationExpectedConfigurationVersion, StringComparison.Ordinal))));

    public bool Accepts(ClaimsPrincipal principal, SubmitCommandRequest command, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(command);

        ClaimsIdentity[] authenticatedIdentities = principal.Identities
            .Where(identity => identity.IsAuthenticated)
            .ToArray();
        if (authenticatedIdentities.Length != 1
            || !string.Equals(
                authenticatedIdentities[0].AuthenticationType,
                DaprInternalAuthenticationOptions.SchemeName,
                StringComparison.Ordinal)
            || authenticatedIdentities[0].FindAll(DaprCallerAppIdClaim).Select(claim => claim.Value).Count(value =>
                string.Equals(value, _agentsAppId, StringComparison.Ordinal)) != 1
            || principal.FindAll(DaprCallerAppIdClaim).Count() != 1
            || !Claims(command.Domain, command.CommandType, key)
            || proofReader?.HasAdmittedProof(principal, command, key, value) != true)
        {
            return false;
        }

        if (IsHostTrustMetadata(key))
        {
            // Host admission adds the delivery nonce and other signed delivery facts; they never assert authority.
            return !string.IsNullOrWhiteSpace(value);
        }

        if (key is ConversationAgentStateIdentity.WorkflowAuthority or ConversationAgentStateIdentity.DeletionAuthority) { return value == "true"; }

        if (string.Equals(key, AgentSetupTrustedExtensions.AgentAdministrator, StringComparison.Ordinal)
            || string.Equals(key, "actor:agentsProviderAdmin", StringComparison.Ordinal)
            || string.Equals(key, "actor:platformOperator", StringComparison.Ordinal)
            || string.Equals(key, "actor:tenantAgentAdministrator", StringComparison.Ordinal))
        {
            return string.Equals(value, "true", StringComparison.Ordinal);
        }

        if (string.Equals(key, AgentSetupTrustedExtensions.ProviderConfigurationObservation, StringComparison.Ordinal))
        {
            return AgentSetupTrustedExtensions.IsCanonicalConfigurationObservation(value);
        }

        if (string.Equals(key, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, StringComparison.Ordinal))
        {
            return AgentSetupTrustedExtensions.TryParseCanonicalObservedAt(value, out _);
        }

        if (!string.Equals(command.CommandType, nameof(ActivateAgent), StringComparison.Ordinal))
        {
            return false;
        }

        if (string.Equals(key, AgentSetupTrustedExtensions.ProviderSelectionValidation, StringComparison.Ordinal))
        {
            return IsCanonicalEnum<ProviderSelectionValidationStatus>(value);
        }

        if (string.Equals(key, AgentSetupTrustedExtensions.ApproverPolicyValidation, StringComparison.Ordinal))
        {
            return IsCanonicalEnum<ApproverPolicyValidationStatus>(value);
        }

        return string.Equals(key, AgentSetupTrustedExtensions.ActivationExpectedConfigurationVersion, StringComparison.Ordinal)
            && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int version)
            && version > 0
            && string.Equals(version.ToString(CultureInfo.InvariantCulture), value, StringComparison.Ordinal);
    }

    private static bool IsHostTrustMetadata(string key)
        => key.Length > HostTrustMetadataPrefix.Length && key.StartsWith(HostTrustMetadataPrefix, StringComparison.Ordinal);

    private static bool IsGovernedCommand(string domain, string commandType)
        => IsInteractionCommand(domain, commandType) || (string.Equals(domain, ProviderCatalogDomain, StringComparison.Ordinal)
                && commandType is nameof(CreateProviderModelEntry) or nameof(UpdateProviderModelEntry)
                    or nameof(EnableProviderModelEntry) or nameof(DisableProviderModelEntry))
            || (string.Equals(domain, TenantProviderEnablementDomain, StringComparison.Ordinal)
                && commandType is nameof(SetTenantProviderModelEnablement) or nameof(DecideProviderDataHandling))
            || (string.Equals(domain, AgentDomain, StringComparison.Ordinal) && _setupCommandTypes.Contains(commandType));

    private static bool IsCanonicalEnum<T>(string value)
        where T : struct, Enum
        => Enum.TryParse(value, ignoreCase: false, out T parsed)
            && string.Equals(Enum.GetName(parsed), value, StringComparison.Ordinal);
}
