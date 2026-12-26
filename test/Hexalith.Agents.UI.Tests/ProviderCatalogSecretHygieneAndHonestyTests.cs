using System;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Threading;
using System.Threading.Tasks;

using Bunit;

using Hexalith.Agents.Contracts.Agent;
using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Contracts.ProviderCatalog.Commands;
using Hexalith.Agents.UI.Components.Pages;
using Hexalith.Agents.UI.Components.Shared;
using Hexalith.Agents.UI.Resources;
using Hexalith.Agents.UI.Services.Gateways;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.FluentUI.AspNetCore.Components;

using NSubstitute;

using Shouldly;

namespace Hexalith.Agents.UI.Tests;

/// <summary>
/// Story 5.25 (R11, R14): verifies Platform Operator configuration-reference input masking, autocomplete-off,
/// non-echo of stored or rejected values, non-Success status badge honesty for non-selectable/unconfigured
/// enabled entries while preserving <c>HistoricalSelection</c>, and Tenant UI secret non-disclosure with
/// <c>PlatformNotReady</c> in both <c>en</c> and <c>fr</c>.
/// </summary>
public sealed class ProviderCatalogSecretHygieneAndHonestyTests : AgentsTestContext
{
    private const string StoredHandle = "cfg-stored-secret-ref-991";
    private const string RejectedHandle = "cfg-rejected-secret-ref-777";

    private static readonly ResourceManager _resources = new(
        "Hexalith.Agents.UI.Resources.AgentsResources",
        typeof(AgentsResources).Assembly);

    [Fact]
    public async Task Platform_editor_masks_configuration_reference_disables_autocomplete_and_never_echoes_stored_or_rejected_values()
    {
        UseCatalogIdentities("01ARZ3NDEKTSV4RRFFQ69G5FAV", "01ARZ3NDEKTSV4RRFFQ69G5FAW");
        ProviderCatalogEntryView entry = AgentUiTestData.Entry("openai", "gpt-4o", configurationReferenceId: StoredHandle) with
        {
            DataHandling = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1),
        };
        CatalogGateway.ListEntriesAsync(Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ProviderCatalogInspectionResult.Success(
                [entry],
                projectionVersion: "1",
                freshness: AgentSetupFreshness.Current,
                truthState: AgentSetupTruthState.ProjectionConfirmed)));
        CatalogGateway.UpdateAsync(Arg.Any<UpdateProviderModelEntry>(), Arg.Any<ProviderCatalogCommandAcceptance>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ProviderCatalogWriteResult.Failed(AgentSetupWriteStatus.Rejected)));

        IRenderedComponent<ProviderCatalog> cut = RenderPage<ProviderCatalog>();
        cut.WaitForAssertion(() => cut.Find("[data-testid='agents-provider-catalog-edit']"));
        cut.Find("[data-testid='agents-provider-catalog-edit']").Click();
        cut.WaitForAssertion(() => cut.Find("[data-testid='agents-provider-catalog-configuration-reference-input']"));

        var input = cut.Find("[data-testid='agents-provider-catalog-configuration-reference-input']");
        input.GetAttribute("type").ShouldBe("password");
        input.GetAttribute("autocomplete").ShouldBe("off");
        cut.Markup.ShouldNotContain(StoredHandle);

        // Local validation failure (invalid currency) must clear and never echo the entered reference value.
        cut.Find("[data-testid='agents-provider-catalog-currency-input']").Change("BAD!");
        input.Change(RejectedHandle);
        await cut.Find("[data-testid='agents-provider-catalog-save']").ClickAsync(new MouseEventArgs());

        await CatalogGateway.DidNotReceive().UpdateAsync(
            Arg.Any<UpdateProviderModelEntry>(),
            Arg.Any<ProviderCatalogCommandAcceptance>(),
            Arg.Any<CancellationToken>());
        cut.Markup.ShouldNotContain(RejectedHandle);
        cut.Markup.ShouldNotContain(StoredHandle);
        string.IsNullOrEmpty(
                cut.Find("[data-testid='agents-provider-catalog-configuration-reference-input']")
                    .GetAttribute("value"))
            .ShouldBeTrue();

        // Server-side rejection must likewise dispatch the candidate and never echo the rejected handle.
        cut.Find("[data-testid='agents-provider-catalog-currency-input']").Change("USD");
        cut.Find("[data-testid='agents-provider-catalog-configuration-reference-input']").Change(RejectedHandle);
        await cut.Find("[data-testid='agents-provider-catalog-save']").ClickAsync(new MouseEventArgs());

        await CatalogGateway.Received(1).UpdateAsync(
            Arg.Is<UpdateProviderModelEntry>(command => command.ConfigurationReferenceId == RejectedHandle),
            Arg.Any<ProviderCatalogCommandAcceptance>(),
            Arg.Any<CancellationToken>());
        cut.Markup.ShouldNotContain(RejectedHandle);
        cut.Markup.ShouldNotContain(StoredHandle);
        string.IsNullOrEmpty(
                cut.Find("[data-testid='agents-provider-catalog-configuration-reference-input']")
                    .GetAttribute("value"))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("en", "Configured", "Not configured", "Blocked", "Disabled (historical selection)")]
    [InlineData("fr", "Configuré", "Non configuré", "Bloqué", "Désactivé (sélection historique)")]
    public void Platform_catalog_renders_honest_non_success_badges_for_unconfigured_and_blocked_entries_in_en_and_fr(
        string cultureName,
        string configuredLabel,
        string notConfiguredLabel,
        string blockedLabel,
        string historicalLabel)
    {
        Services.AddSingleton<IStringLocalizer<AgentsResources>>(new CultureResourceLocalizer(cultureName));
        ProviderCatalogEntryView configuredReady = AgentUiTestData.Entry(
            "openai", "gpt-ready", ProviderModelStatus.Enabled, ProviderConfigurationState.Configured,
            configurationReferenceId: StoredHandle, isSelectable: true);
        ProviderCatalogEntryView unconfigured = AgentUiTestData.Entry(
            "openai", "gpt-unconfigured", ProviderModelStatus.Enabled, ProviderConfigurationState.NotConfigured,
            configurationReferenceId: StoredHandle, isSelectable: false);
        ProviderCatalogEntryView enabledBlocked = AgentUiTestData.Entry(
            "openai", "gpt-unpriced", ProviderModelStatus.Enabled, ProviderConfigurationState.Configured,
            configurationReferenceId: StoredHandle, isSelectable: false);
        ProviderCatalogEntryView historical = AgentUiTestData.Entry(
            "openai", "gpt-legacy", ProviderModelStatus.Disabled, ProviderConfigurationState.Configured,
            configurationReferenceId: StoredHandle, isSelectable: false);

        CatalogGateway.ListEntriesAsync(Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(ProviderCatalogInspectionResult.Success(
                [configuredReady, unconfigured, enabledBlocked, historical],
                projectionVersion: "4",
                freshness: AgentSetupFreshness.Current,
                truthState: AgentSetupTruthState.ProjectionConfirmed)));

        IRenderedComponent<ProviderCatalog> cut = RenderPage<ProviderCatalog>();
        cut.WaitForAssertion(() => cut.FindAll("[data-testid='provider-status-badge']").Count.ShouldBe(4));

        cut.Markup.ShouldNotContain(StoredHandle);
        var badges = cut.FindComponents<ProviderStatusBadge>();
        badges.Count.ShouldBe(4);

        // Only the genuinely ready + selectable entry may render Enabled (Success).
        badges.Count(component => component.Instance.State == ProviderReadinessState.Enabled).ShouldBe(1);
        badges.Single(component => component.Instance.State == ProviderReadinessState.Enabled)
            .FindComponent<FluentBadge>().Instance.Color.ShouldBe(BadgeColor.Success);

        badges.Single(component => component.Instance.State == ProviderReadinessState.NotConfigured)
            .FindComponent<FluentBadge>().Instance.Color.ShouldBe(BadgeColor.Severe);
        badges.Single(component => component.Instance.State == ProviderReadinessState.Blocked)
            .FindComponent<FluentBadge>().Instance.Color.ShouldBe(BadgeColor.Severe);
        badges.Single(component => component.Instance.State == ProviderReadinessState.HistoricalSelection)
            .FindComponent<FluentBadge>().Instance.Color.ShouldBe(BadgeColor.Subtle);

        string text = cut.VisibleText();
        text.ShouldContain(configuredLabel);
        text.ShouldContain(notConfiguredLabel);
        text.ShouldContain(blockedLabel);
        text.ShouldContain(historicalLabel);
    }

    [Theory]
    [InlineData("en", "Platform not ready")]
    [InlineData("fr", "Plateforme non prête")]
    public void Tenant_catalog_renders_platform_not_ready_and_omits_secret_controls_configured_state_and_secret_reasons(
        string cultureName,
        string expectedPlatformNotReadyLabel)
    {
        Services.AddSingleton<IStringLocalizer<AgentsResources>>(new CultureResourceLocalizer(cultureName));
        var terms = new ProviderDataHandlingRecord(30, false, ["EU"], "terms-v1", 1, new DateTimeOffset(2026, 12, 26, 0, 0, 0, TimeSpan.Zero));
        TenantProviderCatalogEntryView notReady = new(
            "openai",
            "gpt-4o",
            "OpenAI GPT-4o",
            PlatformEnabled: true,
            TenantEnabled: true,
            SupportsTextGeneration: true,
            ContextWindowTokenLimit: 128_000,
            MaxOutputTokenLimit: 16_000,
            TimeoutPolicy: new ProviderModelTimeoutPolicy(30_000, 3),
            SafeCapabilityFlags: ProviderModelCapabilityFlags.Streaming,
            CapabilityVersion: 2,
            Pricing: new ProviderModelPricing("USD", 0.002m, 0.008m, 1),
            DataHandling: terms,
            IsSelectableForNewActiveUse: false,
            DataHandlingStatus: "PlatformNotReady",
            GraceExpiresAt: null,
            InForceDataHandlingVersion: 1,
            TenantRevision: 2);

        CatalogGateway.ListTenantEntriesAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TenantProviderCatalogInspectionResult(
                ProviderCatalogInspectionStatus.Success,
                [notReady],
                PlatformProjectionVersion: "2",
                TenantProjectionVersion: "2",
                Freshness: AgentSetupFreshness.Current,
                TruthState: AgentSetupTruthState.ProjectionConfirmed)));

        IRenderedComponent<TenantProviderCatalog> cut = RenderPage<TenantProviderCatalog>();
        cut.WaitForAssertion(() => cut.Find("[data-testid='agents-tenant-provider-grid']"));

        cut.VisibleText().ShouldContain(expectedPlatformNotReadyLabel);
        cut.FindAll("[data-testid='agents-provider-catalog-configuration-reference-input']").ShouldBeEmpty();
        cut.FindAll("[data-testid='agents-provider-catalog-configured']").ShouldBeEmpty();
        cut.Markup.ShouldNotContain("type=\"password\"");
        cut.Markup.ShouldNotContain("ConfigurationReference");
        cut.Markup.ShouldNotContain("NotConfigured");
        cut.Markup.ShouldNotContain("Secret");
        cut.Markup.ShouldNotContain("Denied");
        cut.Markup.ShouldNotContain("Unresolved");
    }

    private sealed class CultureResourceLocalizer(string cultureName) : IStringLocalizer<AgentsResources>
    {
        private readonly CultureInfo _culture = CultureInfo.GetCultureInfo(cultureName);

        public LocalizedString this[string name]
        {
            get
            {
                string? value = _resources.GetString(name, _culture);
                return new LocalizedString(name, value ?? name, resourceNotFound: value is null);
            }
        }

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                string? format = _resources.GetString(name, _culture);
                string rendered = format is null
                    ? name
                    : string.Format(_culture, format, arguments);
                return new LocalizedString(name, rendered, resourceNotFound: format is null);
            }
        }

        public System.Collections.Generic.IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
            => [];
    }
}
