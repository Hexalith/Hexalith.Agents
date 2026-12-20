using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.Agents.Contracts.Readiness;

using Shouldly;

namespace Hexalith.Agents.Contracts.Tests;

/// <summary>Offline tenant Provider contract cases using only supplied synthetic times.</summary>
public sealed class ProviderReadinessContractTests
{
    private static readonly DateTimeOffset _evaluation = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Checks every declared combination including sentinels, and both forms of construction.</summary>
    [Fact]
    public void OnlyPublishedTriplesAreValid()
    {
        foreach (ProviderOperationalState state in Enum.GetValues<ProviderOperationalState>())
        {
            foreach (ReadinessCallability verdict in Enum.GetValues<ReadinessCallability>())
            {
                foreach (ProviderReadinessReasonCode reason in Enum.GetValues<ProviderReadinessReasonCode>())
                {
                    bool valid = (state, verdict, reason) is
                        (ProviderOperationalState.Ready, ReadinessCallability.Callable, ProviderReadinessReasonCode.None)
                        or (ProviderOperationalState.Degraded, ReadinessCallability.Callable, ProviderReadinessReasonCode.NonBlockingOperationalWarning)
                        or (ProviderOperationalState.Blocked, ReadinessCallability.Blocked, >= ProviderReadinessReasonCode.DependencyUnavailable);
                    if (!valid)
                    {
                        Should.Throw<ArgumentException>(() => Create(state, verdict, reason));
                        continue;
                    }

                    ulong inForce = reason == ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed ? 4UL : 5UL;
                    ProviderReadinessResult result = Create(state, verdict, reason, inForce);
                    ProviderReadinessResult copy = ReadinessJson.ReadProvider(JsonSerializer.Serialize(result));
                    copy.OperationalState.ShouldBe(state);
                    copy.Callability.ShouldBe(verdict);
                    copy.ReasonCode.ShouldBe((int)reason is 7 or 8 or 9 or 10 or 12 or 13
                        ? ProviderReadinessReasonCode.PlatformNotReady : reason);
                }
            }
        }
    }

    /// <summary>Platform faults arriving by register name or ordinal are masked before disclosure.</summary>
    [Theory]
    [InlineData("Unconfigured", 7)]
    [InlineData("Unpriced", 8)]
    [InlineData("InvalidLimits", 9)]
    [InlineData("SecretUnavailable", 10)]
    [InlineData("AdapterUnavailable", 12)]
    [InlineData("ProviderHealthFailed", 13)]
    public void PlatformFaultsNeverReachTenants(string name, int ordinal)
    {
        JsonNode node = JsonSerializer.SerializeToNode(Create(ProviderOperationalState.Blocked,
            ReadinessCallability.Blocked, ProviderReadinessReasonCode.Disabled))!;
        foreach (JsonNode token in new JsonNode[] { name, ordinal })
        {
            node["ReasonCode"] = token;
            ProviderReadinessResult result = ReadinessJson.ReadProvider(node.ToJsonString());
            result.ReasonCode.ShouldBe(ProviderReadinessReasonCode.PlatformNotReady);
            JsonSerializer.Serialize(result).ShouldNotContain(name);
        }
    }

    /// <summary>Preserves the ten fields, unsigned versions and the exclusive grace deadline.</summary>
    [Fact]
    public void ProviderWireContractPreservesVersionsAndFreshness()
    {
        ProviderReadinessResult result = Create(inForce: 4, grace: _evaluation.AddHours(1));
        JsonObject wire = JsonSerializer.SerializeToNode(result)!.AsObject();
        wire.Select(pair => pair.Key).Order().ShouldBe(new[]
        {
            "OperationalState", "Callability", "ReasonCode", "CapabilityVersion", "CurrentDataHandlingVersion",
            "InForceDataHandlingVersion", "GraceExpiresAt", "ObservedAt", "ValidUntil", "Freshness",
        }.Order());
        wire["Freshness"]!.AsObject().Select(pair => pair.Key).Order().ShouldBe(new[]
        {
            "Version", "Basis", "EvaluatedAt", "ExpectedRevision", "ObservedRevision", "ValidUntil",
        }.Order());
        ProviderReadinessResult copy = ReadinessJson.ReadProvider(wire.ToJsonString());
        copy.CapabilityVersion.ShouldBe(ulong.MaxValue);
        copy.CurrentDataHandlingVersion.ShouldBe(5UL);
        copy.InForceDataHandlingVersion.ShouldBe(4UL);
        copy.GraceExpiresAt.ShouldBe(_evaluation.AddHours(1));
        copy.ObservedAt.ShouldBe(_evaluation);
        copy.ValidUntil.ShouldBe(_evaluation.AddHours(1));
        copy.Freshness.ValidUntil.ShouldBe(copy.ValidUntil);
        copy.Freshness.EvaluatedAt.ShouldBe(_evaluation);
        copy.Callability.ShouldBe(ReadinessCallability.Callable);
    }

    /// <summary>Delayed evaluation cannot extend the maximum grace window from the observation.</summary>
    [Fact]
    public void GraceIsBoundedFromObservation()
    {
        DateTimeOffset observation = _evaluation.AddDays(-1);
        DateTimeOffset deadline = observation.AddDays(30);
        ProviderReadinessResult result = Create(inForce: 4, observed: observation, grace: deadline);
        result.GraceExpiresAt.ShouldBe(deadline);
        Should.Throw<ArgumentException>(() => Create(inForce: 4, observed: observation, grace: deadline.AddTicks(1)));
        JsonNode wire = JsonSerializer.SerializeToNode(result)!;
        wire["GraceExpiresAt"] = deadline.AddTicks(1);
        AssertRejected(wire);
    }

    /// <summary>All Provider instants must be explicit UTC, including nullable grace and nested freshness.</summary>
    [Theory]
    [InlineData("EvaluatedAt", "2026-12-01T12:00:00")]
    [InlineData("ObservedAt", "2026-12-01T12:00:00")]
    [InlineData("ValidUntil", "2026-12-01T13:00:00")]
    [InlineData("GraceExpiresAt", "2026-12-01T13:00:00")]
    public void ProviderRequiresExplicitUtc(string name, string instant)
    {
        string json = JsonSerializer.Serialize(Create(inForce: 4, grace: _evaluation.AddHours(1)));
        string field = $"\"{name}\":\"{instant}";
        foreach (string suffix in new[] { "", "-00:00", "+01:00" })
        {
            string invalid = json.Replace(field + "+00:00", field + suffix, StringComparison.Ordinal);
            Should.Throw<JsonException>(() => ReadinessJson.ReadProvider(invalid));
        }

        ReadinessJson.ReadProvider(json.Replace("+00:00", "Z", StringComparison.Ordinal)).ObservedAt.ShouldBe(_evaluation);
    }

    /// <summary>Provider validity may end at the grace deadline or earlier.</summary>
    [Fact]
    public void CallableProviderCannotOutlastGrace()
    {
        DateTimeOffset grace = _evaluation.AddHours(1);
        Create(inForce: 4, grace: grace, expiry: grace.AddTicks(-1)).Callability.ShouldBe(ReadinessCallability.Callable);
        Should.Throw<ArgumentException>(() => Create(inForce: 4, grace: grace, expiry: grace.AddTicks(1)));
        JsonNode node = JsonSerializer.SerializeToNode(Create(inForce: 4, grace: grace))!;
        node["GraceExpiresAt"] = grace.AddTicks(-1);
        AssertRejected(node);
    }

    /// <summary>Both property naming conventions reject a second assignment to any proof field.</summary>
    [Theory]
    [InlineData(false, "ReasonCode", "ReasonCode", "\"Disabled\"")]
    [InlineData(true, "callability", "Callability", "\"Blocked\"")]
    [InlineData(false, "Version", "Version", "0")]
    [InlineData(true, "basis", "Basis", "\"RevisionLag\"")]
    public void RepeatedProviderFieldsAreRejected(bool web, string field, string duplicate, string conflict)
    {
        JsonSerializerOptions options = web ? JsonSerializerOptions.Web : JsonSerializerOptions.Default;
        string json = JsonSerializer.Serialize(Create(), options);
        ReadinessJson.ReadProvider(json).Callability.ShouldBe(ReadinessCallability.Callable);
        string repeated = json.Replace($"\"{field}\":", $"\"{duplicate}\":{conflict},\"{field}\":", StringComparison.Ordinal);
        Should.Throw<JsonException>(() => ReadinessJson.ReadProvider(repeated));
    }

    /// <summary>Checks strict boundaries against server time in constructors and incoming JSON.</summary>
    [Fact]
    public void InvalidWindowsAndLapsedTermsBlockWithSafeReasons()
    {
        AssertBlocked(Create(observed: _evaluation.AddTicks(1)), ProviderReadinessReasonCode.Stale);
        AssertBlocked(Create(expiry: _evaluation), ProviderReadinessReasonCode.Stale);
        AssertBlocked(Create(inForce: 4, grace: _evaluation), ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed);
        AssertBlocked(Create(inForce: 4), ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed);
        AssertBlocked(Create(ProviderOperationalState.Blocked, ReadinessCallability.Blocked,
            ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed, inForce: 4, grace: _evaluation),
            ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed);
        JsonNode wire = JsonSerializer.SerializeToNode(Create(inForce: 4, grace: _evaluation.AddHours(1)))!;
        wire["GraceExpiresAt"] = _evaluation;
        AssertBlocked(ReadinessJson.ReadProvider(wire.ToJsonString()), ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed);
        wire["ObservedAt"] = _evaluation.AddSeconds(1);
        AssertBlocked(ReadinessJson.ReadProvider(wire.ToJsonString()), ProviderReadinessReasonCode.Stale);
    }

    /// <summary>Rejects missing, unknown or contradictory Provider evidence.</summary>
    [Fact]
    public void MalformedProofCannotYieldSuccess()
    {
        Should.Throw<ArgumentException>(() => Create(reason: (ProviderReadinessReasonCode)999));
        Should.Throw<ArgumentException>(() => Create(inForce: 6));
        Should.Throw<ArgumentException>(() => Create(ProviderOperationalState.Blocked, ReadinessCallability.Blocked,
            ProviderReadinessReasonCode.DataHandlingAcceptanceLapsed));
        Should.Throw<ArgumentException>(() => Create(grace: _evaluation.AddDays(1)));
        Should.Throw<ArgumentException>(() => Create(inForce: 4, grace: _evaluation.AddDays(31)));
        Should.Throw<ArgumentException>(() => Create(observed: _evaluation.ToOffset(TimeSpan.FromHours(1))));
        JsonObject wire = JsonSerializer.SerializeToNode(Create())!.AsObject();
        foreach (string key in wire.Select(p => p.Key).Where(key => key != "GraceExpiresAt"))
        {
            JsonObject missing = wire.DeepClone().AsObject();
            missing.Remove(key);
            AssertRejected(missing);
        }

        foreach (string key in new[] { "ReasonCode", "OperationalState", "Callability" })
        {
            JsonNode unknown = wire.DeepClone();
            unknown[key] = "FutureValue";
            AssertRejected(unknown);
            unknown[key] = 999;
            AssertRejected(unknown);
        }

        foreach (string key in new[] { "Version", "Basis", "EvaluatedAt", "ValidUntil" })
        {
            JsonNode missing = wire.DeepClone();
            missing["Freshness"]!.AsObject().Remove(key);
            AssertRejected(missing);
        }

        foreach (string key in new[] { "CapabilityVersion", "CurrentDataHandlingVersion" })
        {
            JsonNode zero = wire.DeepClone();
            zero[key] = 0;
            AssertRejected(zero);
        }

        wire["ValidUntil"] = _evaluation.AddSeconds(10);
        AssertRejected(wire);
    }

    /// <summary>Revision lag is distinct from readiness and cannot stand in for the validity window.</summary>
    [Fact]
    public void FreshnessIsDiscriminatedAndVersioned()
    {
        var lag = new ReadinessFreshness(1, FreshnessBasis.RevisionLag, _evaluation, 6, 5, null);
        JsonNode wire = JsonSerializer.SerializeToNode(lag)!;
        ReadinessFreshness copy = wire.Deserialize<ReadinessFreshness>()!;
        copy.ExpectedRevision.ShouldBe(6);
        copy.ObservedRevision.ShouldBe(5);
        Should.Throw<ArgumentException>(() => Create(freshness: lag));
        Should.Throw<ArgumentException>(() => new ReadinessFreshness(1, FreshnessBasis.RevisionLag, _evaluation, null, null, null));
        Should.Throw<ArgumentException>(() => new ReadinessFreshness(1, FreshnessBasis.ValidityWindow, _evaluation, 6, 5, _evaluation));
        Should.Throw<ArgumentException>(() => new ReadinessFreshness(2, FreshnessBasis.ValidityWindow, _evaluation, null, null, _evaluation));
        Should.Throw<ArgumentException>(() => new ReadinessFreshness(1, (FreshnessBasis)99, _evaluation, null, null, _evaluation));
    }

    /// <summary>Pins the additive enum names and wire ordinals independently of the shipped snapshot.</summary>
    [Fact]
    public void ProviderOrdinalsAreStable()
    {
        Pin<FreshnessBasis>("Unknown ValidityWindow RevisionLag");
        Pin<ProviderOperationalState>("Unknown Ready Degraded Blocked");
        Pin<ReadinessCallability>("Unknown Callable Blocked");
        Pin<ProviderReadinessReasonCode>("Unknown None NonBlockingOperationalWarning DependencyUnavailable EntryMissing Stale "
            + "Disabled Unconfigured Unpriced InvalidLimits PlatformAccessUnavailable CapabilityVersionRegressed AdapterUnavailable "
            + "ProviderHealthFailed Indeterminate CurrencyMismatch DataHandlingAcceptanceLapsed PlatformNotReady");
    }

    /// <summary>Checks every name at its exact numeric position.</summary>
    internal static void Pin<T>(string expected)
        where T : struct, Enum
    {
        string[] names = expected.Split(' ');
        Enum.GetNames<T>().ShouldBe(names);
        Enum.GetValues<T>().Select(value => Convert.ToInt32(value)).ShouldBe(Enumerable.Range(0, names.Length));
    }

    private static void AssertRejected(JsonNode wire)
    {
        Exception? error = Record.Exception(() => { _ = ReadinessJson.ReadProvider(wire.ToJsonString()); });
        (error is JsonException or ArgumentException).ShouldBeTrue(wire.ToJsonString());
    }

    private static void AssertBlocked(ProviderReadinessResult result, ProviderReadinessReasonCode reason)
    {
        result.OperationalState.ShouldBe(ProviderOperationalState.Blocked);
        result.Callability.ShouldBe(ReadinessCallability.Blocked);
        result.ReasonCode.ShouldBe(reason);
        result.GraceExpiresAt.ShouldBeNull();
    }

    private static ProviderReadinessResult Create(
        ProviderOperationalState state = ProviderOperationalState.Ready,
        ReadinessCallability verdict = ReadinessCallability.Callable,
        ProviderReadinessReasonCode reason = ProviderReadinessReasonCode.None,
        ulong inForce = 5,
        DateTimeOffset? grace = null,
        DateTimeOffset? observed = null,
        DateTimeOffset? expiry = null,
        ReadinessFreshness? freshness = null)
        => new(state, verdict, reason, ulong.MaxValue, 5, inForce, grace, observed ?? _evaluation, expiry ?? _evaluation.AddHours(1),
            freshness ?? new ReadinessFreshness(1, FreshnessBasis.ValidityWindow, _evaluation, null, null, expiry ?? _evaluation.AddHours(1)));
}
