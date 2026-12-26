using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.EventStore;
using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Shouldly;

namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Story 5.25 (R4, R9): verifies <see cref="AgentsEventStoreServiceCollectionExtensions.AddAgentsEventStore"/>
/// claims and validates <c>provider:configurationObservation</c> / <c>provider:configurationObservedAt</c>
/// strictly on catalog create/update commands with admitted proof, rejects forged/unverified/malformed extensions,
/// and keeps idempotent retries stable across fresh observation timestamps.
/// </summary>
public sealed class ProviderSecretObservationGatewayTests
{
    private const string AgentsAppId = "agents";
    private const string CanonicalObservedAt = "2026-12-26T12:00:00.0000000+00:00";

    [Theory]
    [InlineData(nameof(CreateProviderModelEntry), "Resolvable", CanonicalObservedAt, true)]
    [InlineData(nameof(CreateProviderModelEntry), "Missing", CanonicalObservedAt, true)]
    [InlineData(nameof(CreateProviderModelEntry), "Denied", CanonicalObservedAt, true)]
    [InlineData(nameof(CreateProviderModelEntry), "Unresolved", CanonicalObservedAt, true)]
    [InlineData(nameof(CreateProviderModelEntry), "Unavailable", CanonicalObservedAt, true)]
    [InlineData(nameof(UpdateProviderModelEntry), "Resolvable", "2026-12-26T12:00:00.0000000Z", true)]
    [InlineData(nameof(CreateProviderModelEntry), "Unknown", CanonicalObservedAt, false)]
    [InlineData(nameof(CreateProviderModelEntry), "resolvable", CanonicalObservedAt, false)]
    [InlineData(nameof(CreateProviderModelEntry), "5", CanonicalObservedAt, false)]
    [InlineData(nameof(CreateProviderModelEntry), "Configured", CanonicalObservedAt, false)]
    [InlineData(nameof(CreateProviderModelEntry), "Resolvable", "0001-01-01T00:00:00.0000000+00:00", false)]
    [InlineData(nameof(CreateProviderModelEntry), "Resolvable", "2026-12-26", false)]
    [InlineData(nameof(CreateProviderModelEntry), "Resolvable", "2026-12-26T12:00:00Z", false)]
    [InlineData(nameof(CreateProviderModelEntry), "Resolvable", "2026-12-26T12:00:00.0000000", false)]
    public void Gateway_trust_policy_accepts_only_admitted_canonical_observation_and_observed_at(
        string commandType,
        string observationValue,
        string observedAtValue,
        bool expectedAccepted)
    {
        ServiceCollection services = new();
        _ = services.AddAgentsEventStore(AgentsAppId, new FixtureTrustedCommandProofReader());
        using ServiceProvider provider = services.BuildServiceProvider();
        ITrustedCommandExtensionPolicy policy = provider.GetRequiredService<ITrustedCommandExtensionPolicy>();

        ClaimsPrincipal agentsPrincipal = AgentsPrincipal(AgentsAppId);
        SubmitCommandRequest command = CatalogRequest(commandType);

        policy.Claims(ProviderCatalogIdentity.Domain, commandType, AgentSetupTrustedExtensions.ProviderConfigurationObservation).ShouldBeTrue();
        policy.Claims(ProviderCatalogIdentity.Domain, commandType, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt).ShouldBeTrue();

        bool obsAccepted = policy.Accepts(agentsPrincipal, command, AgentSetupTrustedExtensions.ProviderConfigurationObservation, observationValue);
        bool tsAccepted = policy.Accepts(agentsPrincipal, command, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, observedAtValue);

        (obsAccepted && tsAccepted).ShouldBe(expectedAccepted);
    }

    [Theory]
    [InlineData("provider-catalog", nameof(EnableProviderModelEntry))]
    [InlineData("provider-catalog", nameof(DisableProviderModelEntry))]
    [InlineData("tenant-provider-enablement", nameof(SetTenantProviderModelEnablement))]
    [InlineData("tenant-provider-enablement", nameof(DecideProviderDataHandling))]
    public void Gateway_trust_policy_rejects_secret_observation_keys_on_non_create_update_commands(
        string domain,
        string commandType)
    {
        ServiceCollection services = new();
        _ = services.AddAgentsEventStore(AgentsAppId, new FixtureTrustedCommandProofReader());
        using ServiceProvider provider = services.BuildServiceProvider();
        ITrustedCommandExtensionPolicy policy = provider.GetRequiredService<ITrustedCommandExtensionPolicy>();

        SubmitCommandRequest request = CatalogRequest(commandType) with { Domain = domain };
        ClaimsPrincipal agentsPrincipal = AgentsPrincipal(AgentsAppId);

        policy.Claims(domain, commandType, AgentSetupTrustedExtensions.ProviderConfigurationObservation).ShouldBeFalse();
        policy.Claims(domain, commandType, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt).ShouldBeFalse();
        policy.Accepts(agentsPrincipal, request, AgentSetupTrustedExtensions.ProviderConfigurationObservation, "Resolvable").ShouldBeFalse();
        policy.Accepts(agentsPrincipal, request, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, CanonicalObservedAt).ShouldBeFalse();
    }

    [Fact]
    public void Gateway_trust_policy_rejects_unadmitted_proof_and_foreign_workload_for_secret_observation_extensions()
    {
        IAgentsTrustedCommandProofReader denyingProof = Substitute.For<IAgentsTrustedCommandProofReader>();
        denyingProof.HasAdmittedProof(Arg.Any<ClaimsPrincipal>(), Arg.Any<SubmitCommandRequest>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(false);

        ServiceCollection noProofServices = new();
        _ = noProofServices.AddAgentsEventStore(AgentsAppId, proofReader: null);
        using ServiceProvider noProofProvider = noProofServices.BuildServiceProvider();
        ITrustedCommandExtensionPolicy noProofPolicy = noProofProvider.GetRequiredService<ITrustedCommandExtensionPolicy>();

        ServiceCollection deniedProofServices = new();
        _ = deniedProofServices.AddAgentsEventStore(AgentsAppId, denyingProof);
        using ServiceProvider deniedProofProvider = deniedProofServices.BuildServiceProvider();
        ITrustedCommandExtensionPolicy deniedProofPolicy = deniedProofProvider.GetRequiredService<ITrustedCommandExtensionPolicy>();

        ServiceCollection admittedServices = new();
        _ = admittedServices.AddAgentsEventStore(AgentsAppId, new FixtureTrustedCommandProofReader());
        using ServiceProvider admittedProvider = admittedServices.BuildServiceProvider();
        ITrustedCommandExtensionPolicy admittedPolicy = admittedProvider.GetRequiredService<ITrustedCommandExtensionPolicy>();

        SubmitCommandRequest request = CatalogRequest(nameof(CreateProviderModelEntry));
        ClaimsPrincipal validAgents = AgentsPrincipal(AgentsAppId);
        ClaimsPrincipal foreignAgents = AgentsPrincipal("foreign-app");

        noProofPolicy.Accepts(validAgents, request, AgentSetupTrustedExtensions.ProviderConfigurationObservation, "Resolvable").ShouldBeFalse();
        noProofPolicy.Accepts(validAgents, request, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, CanonicalObservedAt).ShouldBeFalse();
        deniedProofPolicy.Accepts(validAgents, request, AgentSetupTrustedExtensions.ProviderConfigurationObservation, "Resolvable").ShouldBeFalse();
        deniedProofPolicy.Accepts(validAgents, request, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, CanonicalObservedAt).ShouldBeFalse();
        admittedPolicy.Accepts(foreignAgents, request, AgentSetupTrustedExtensions.ProviderConfigurationObservation, "Resolvable").ShouldBeFalse();
        admittedPolicy.Accepts(foreignAgents, request, AgentSetupTrustedExtensions.ProviderConfigurationObservedAt, CanonicalObservedAt).ShouldBeFalse();
    }

    [Theory]
    [InlineData(nameof(CreateProviderModelEntry))]
    [InlineData(nameof(UpdateProviderModelEntry))]
    public void Retry_digest_and_canonical_intent_ignore_ephemeral_secret_observation_timestamps(string commandType)
    {
        ServiceCollection services = new();
        _ = services.AddAgentsEventStore(AgentsAppId, new FixtureTrustedCommandProofReader());
        using ServiceProvider provider = services.BuildServiceProvider();

        IIdempotencyIntentAdapter adapter = provider.GetServices<IIdempotencyIntentAdapter>()
            .Single(item => item.CommandType == commandType);
        ICoordinatedCommandPolicy coordinator = provider.GetRequiredService<ICoordinatedCommandPolicy>();

        DateTimeOffset now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        ProviderDataHandlingRecord terms = new(30, false, ["EU"], "terms-v1", 1, now);
        ProviderModelPricing pricing = new("USD", 0.002m, 0.008m, 1);
        ProviderModelTimeoutPolicy timeout = new(30_000, 3);
        byte[] payload = commandType == nameof(CreateProviderModelEntry)
            ? JsonSerializer.SerializeToUtf8Bytes(new CreateProviderModelEntry(
                "openai", "gpt-4o", "OpenAI GPT-4o", true, true, 128_000, 16_000, timeout,
                ProviderModelCapabilityFlags.Streaming, "cfg-openai", pricing, terms))
            : JsonSerializer.SerializeToUtf8Bytes(new UpdateProviderModelEntry(
                "openai", "gpt-4o", "OpenAI GPT-4o", true, 128_000, 16_000, timeout,
                ProviderModelCapabilityFlags.Streaming, "cfg-openai", pricing, 1, terms));

        string entryId = ProviderCatalogIdentity.EntryId("openai", "gpt-4o");
        var firstExtensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["actor:agentsProviderAdmin"] = "true",
            [AgentSetupTrustedExtensions.ProviderConfigurationObservation] = "Resolvable",
            [AgentSetupTrustedExtensions.ProviderConfigurationObservedAt] = AgentSetupTrustedExtensions.FormatCanonicalObservedAt(now),
        };
        var retryExtensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["actor:agentsProviderAdmin"] = "true",
            [AgentSetupTrustedExtensions.ProviderConfigurationObservation] = "Unavailable",
            [AgentSetupTrustedExtensions.ProviderConfigurationObservedAt] = AgentSetupTrustedExtensions.FormatCanonicalObservedAt(now.AddSeconds(30)),
        };

        var firstIntent = adapter.CreateIntent(new IdempotencyIntentCommand(
            commandType, ProviderCatalogIdentity.PlatformTenantId, ProviderCatalogIdentity.Domain, entryId, payload, firstExtensions));
        var retryIntent = adapter.CreateIntent(new IdempotencyIntentCommand(
            commandType, ProviderCatalogIdentity.PlatformTenantId, ProviderCatalogIdentity.Domain, entryId, payload, retryExtensions));

        retryIntent.SemanticPayload.SequenceEqual(firstIntent.SemanticPayload).ShouldBeTrue();
        retryIntent.SemanticOptions.ShouldBe(firstIntent.SemanticOptions);

        var firstEnvelope = new CommandEnvelope("msg-1", ProviderCatalogIdentity.PlatformTenantId,
            ProviderCatalogIdentity.Domain, entryId, commandType, payload, "corr-1", null, "operator", firstExtensions);
        var retryEnvelope = firstEnvelope with { Extensions = retryExtensions };

        coordinator.GetCommandDigest(retryEnvelope).ShouldBe(coordinator.GetCommandDigest(firstEnvelope));
    }

    private static ClaimsPrincipal AgentsPrincipal(string appId)
        => new(new ClaimsIdentity(
            [new Claim("dapr_caller_app_id", appId)],
            DaprInternalAuthenticationOptions.SchemeName));

    private static SubmitCommandRequest CatalogRequest(string commandType)
        => new(
            "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            ProviderCatalogIdentity.PlatformTenantId,
            ProviderCatalogIdentity.Domain,
            ProviderCatalogIdentity.EntryId("openai", "gpt-4o"),
            commandType,
            JsonSerializer.SerializeToElement(new { providerId = "openai", modelId = "gpt-4o" }));
}
