using System.Text.Json;

using Shouldly;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

/// <summary>Exercises the specified readiness cases with a local synthetic oracle, never the public Agents contract.</summary>
public sealed class InferenceBureauLocalReadinessFixtureTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A callable triple requires fresh, trusted, tenant-scoped evidence with every hard gate intact.</summary>
    /// <param name="scenario">The fixture mutation.</param>
    /// <param name="state">The expected operational state.</param>
    /// <param name="callability">The expected callability.</param>
    /// <param name="reason">The expected tenant-safe reason.</param>
    [Theory]
    [InlineData("ready", "Ready", "Callable", "None")]
    [InlineData("degraded", "Degraded", "Callable", "NonBlockingOperationalWarning")]
    [InlineData("unknown", "Blocked", "Blocked", "Indeterminate")]
    [InlineData("missing", "Blocked", "Blocked", "EntryMissing")]
    [InlineData("stale", "Blocked", "Blocked", "Stale")]
    [InlineData("future", "Blocked", "Blocked", "Stale")]
    [InlineData("version", "Blocked", "Blocked", "CapabilityVersionRegressed")]
    [InlineData("disabled", "Blocked", "Blocked", "Disabled")]
    [InlineData("tenant", "Blocked", "Blocked", "EntryMissing")]
    [InlineData("secret", "Blocked", "Blocked", "PlatformNotReady")]
    [InlineData("pricing", "Blocked", "Blocked", "PlatformNotReady")]
    [InlineData("limits", "Blocked", "Blocked", "PlatformNotReady")]
    [InlineData("expired-grace", "Blocked", "Blocked", "DataHandlingAcceptanceLapsed")]
    [InlineData("declined", "Blocked", "Blocked", "DataHandlingAcceptanceLapsed")]
    [InlineData("currency", "Blocked", "Blocked", "CurrencyMismatch")]
    [InlineData("degraded-with-hard-failure", "Blocked", "Blocked", "PlatformNotReady")]
    public void SyntheticReadinessTripleAndRedactionAreFailClosed(string scenario, string state, string callability, string reason)
    {
        if (scenario == "missing")
        {
            EvaluateFixture(null).ShouldBe((state, callability, reason));
            return;
        }

        string tenant = scenario == "tenant" ? "private-foreign-tenant" : "tenant-a";
        DateTimeOffset observed = scenario == "future" ? Now.AddSeconds(1) : Now.AddSeconds(-1);
        DateTimeOffset validUntil = scenario == "stale" ? Now : Now.AddSeconds(1);
        ulong capability = scenario == "version" ? 1UL : 2UL;
        bool enabled = scenario != "disabled";
        bool warned = scenario is "degraded" or "degraded-with-hard-failure";
        bool known = scenario != "unknown";
        string currency = scenario == "currency" ? "EUR" : "USD";
        ulong acceptedDataVersion = scenario is "expired-grace" or "declined" ? 4UL : 5UL;
        DateTimeOffset? grace = scenario switch
        {
            "expired-grace" => Now,
            "declined" => Now.AddSeconds(1),
            _ => null,
        };
        bool declined = scenario == "declined";
        string? privateFault = scenario is "secret" or "pricing" or "limits" or "degraded-with-hard-failure"
            ? "fixture-poison-private-vendor-detail"
            : null;

        var result = EvaluateFixture((tenant, observed, validUntil, capability, enabled, warned, known, currency,
            acceptedDataVersion, grace, declined, privateFault));

        result.ShouldBe((state, callability, reason));
        JsonSerializer.Serialize(new { result.State, result.Callability, result.Reason }).ShouldNotContain("private");
    }

    private static (string State, string Callability, string Reason) EvaluateFixture(
        (string Tenant, DateTimeOffset Observed, DateTimeOffset ValidUntil, ulong Capability, bool Enabled,
        bool Warning, bool Known, string Currency, ulong AcceptedDataVersion, DateTimeOffset? Grace,
        bool Declined, string? PrivateFault)? evidence)
    {
        string? blocker = evidence switch
        {
            null or { Tenant: not "tenant-a" } => "EntryMissing",
            { Observed: var observed, ValidUntil: var validUntil } when observed > Now || validUntil <= Now => "Stale",
            { Known: false } => "Indeterminate",
            { Capability: < 2 } => "CapabilityVersionRegressed",
            { Enabled: false } => "Disabled",
            { PrivateFault: not null } => "PlatformNotReady",
            { Currency: not "USD" } => "CurrencyMismatch",
            { Declined: true } => "DataHandlingAcceptanceLapsed",
            { AcceptedDataVersion: not 5, Grace: var grace } when grace is null || grace <= Now => "DataHandlingAcceptanceLapsed",
            _ => null,
        };
        return blocker is not null
            ? ("Blocked", "Blocked", blocker)
            : evidence is { Warning: true }
                ? ("Degraded", "Callable", "NonBlockingOperationalWarning")
                : ("Ready", "Callable", "None");
    }
}
