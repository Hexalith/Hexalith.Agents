using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Agents.Server.Ports.InferenceBureau;

using Shouldly;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

/// <summary>Qualification regressions over a deterministic vendor HTTP fixture, not a live verdict.</summary>
public sealed class InferenceBureauHttpAdapterTests
{
    private const string Tenant = "tenant-a";
    private const string Body = """{"model":"openai/qualification-fixture","stream":false,"store":false,"max_tokens":20,"messages":[{"role":"system","content":"fixture-secret-instructions"},{"role":"user","content":"fixture-secret-prompt"}]}""";
    private static readonly byte[] DigestKey = Enumerable.Range(1, 32).Select(static n => (byte)n).ToArray();
    private static readonly ImmutableArray<InferenceBureauMessage> Messages =
        [new(InferenceBureauRole.System, "fixture-secret-instructions"), new(InferenceBureauRole.User, "fixture-secret-prompt")];

    /// <summary>A completed but entirely lost response is recovered read-only across new instances.</summary>
    [Fact]
    public async Task LostResponseRestartReturnsExactUsageAndNeverPostsAgain()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        InferenceBureauFixtureAuthority authority = new(prepared);
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "post-lost");
        CancellationToken token = TestContext.Current.CancellationToken;
        using (InferenceBureauHttpAdapter first = Create(prepared, authority, vendor))
        {
            InferenceBureauOutcomeResult lost = await first.DispatchAsync(Tenant, prepared, Messages, token);
            lost.Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);
            lost.Usage.ShouldBeNull();
            JsonSerializer.Serialize(lost).ShouldNotContain("fixture");
        }

        using InferenceBureauHttpAdapter restarted = Create(prepared, authority, vendor);
        InferenceBureauOutcomeResult duplicate = await restarted.DispatchAsync(Tenant, prepared, Messages, token);
        duplicate.Outcome.ShouldBe(InferenceBureauOutcome.NotDispatched);
        InferenceBureauOutcomeResult[] outcomes = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => restarted.RecoverAsync(Tenant, prepared.AttemptId, DateTimeOffset.UtcNow.AddSeconds(3), token)));
        outcomes.ShouldAllBe(result => result.Outcome == InferenceBureauOutcome.SucceededOutputUnavailable
            && result.Usage == new InferenceBureauUsage(12, 9, 1, 2, 0.0011m));
        JsonSerializer.Serialize(outcomes).ShouldNotContain("fixture");
        vendor.Executions.ShouldBe(1);
        vendor.Operations.Length.ShouldBe(9);
        vendor.Operations.Count(static op => op.StartsWith("POST ", StringComparison.Ordinal)).ShouldBe(1);
        vendor.Operations.Count(static op => op == "GET /v1/requests/req_original").ShouldBe(4);
    }

    /// <summary>Successful output reaches only an explicitly chosen transport-local sink.</summary>
    [Fact]
    public async Task FreshCompletionHandsOffOutputOnlyToLocalConsumer()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "success");
        using InferenceBureauHttpAdapter adapter = Create(prepared, new InferenceBureauFixtureAuthority(prepared), vendor);
        InferenceBureauFixtureOutputConsumer consumer = new();
        CancellationToken token = TestContext.Current.CancellationToken;

        InferenceBureauOutcomeResult outcome = await adapter.DispatchAsync(Tenant, prepared, Messages, token, consumer);
        outcome.Outcome.ShouldBe(InferenceBureauOutcome.SucceededOutputDelivered);
        outcome.Usage.ShouldBe(new InferenceBureauUsage(12, 9, 1, 2, 0.0011m));
        consumer.Calls.ShouldBe(1);
        JsonSerializer.Serialize(outcome).ShouldNotContain("fixture");
        vendor.Executions.ShouldBe(1);
    }

    /// <summary>Uncorrelated completion bytes never leave the transport, while exact usage is preserved.</summary>
    /// <param name="behavior">The response or receipt field that breaks correlation.</param>
    [Theory]
    [InlineData("wrong-output-generation")]
    [InlineData("wrong-output-finish")]
    public async Task UncorrelatedCompletionPreservesMeteringWithoutHandoff(string behavior)
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, behavior);
        using InferenceBureauHttpAdapter adapter = Create(prepared, new InferenceBureauFixtureAuthority(prepared), vendor);
        InferenceBureauFixtureOutputConsumer consumer = new();
        InferenceBureauOutcomeResult outcome = await adapter.DispatchAsync(
            Tenant, prepared, Messages, TestContext.Current.CancellationToken, consumer);

        outcome.Outcome.ShouldBe(InferenceBureauOutcome.SucceededOutputUnavailable);
        outcome.Usage.ShouldBe(new InferenceBureauUsage(12, 9, 1, 2, 0.0011m));
        consumer.Calls.ShouldBe(0);
        vendor.Operations[^1].ShouldBe("GET /v1/requests/req_original");
    }

    /// <summary>Pending evidence can settle under the original POST and exact, live data-handling grace.</summary>
    [Fact]
    public async Task PendingLookupSettlesWithoutAnotherPost()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        prepared = prepared with { InForceDataHandlingVersion = 1, GraceExpiresAt = prepared.DispatchExpiresAt.AddDays(1) };
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "pending-then-settled");
        using InferenceBureauHttpAdapter adapter = Create(prepared, new InferenceBureauFixtureAuthority(prepared), vendor);
        InferenceBureauOutcomeResult outcome = await adapter.DispatchAsync(Tenant, prepared, Messages, TestContext.Current.CancellationToken);

        outcome.Outcome.ShouldBe(InferenceBureauOutcome.SucceededOutputUnavailable);
        outcome.Usage.ShouldBe(new InferenceBureauUsage(12, 9, 1, 2, 0.0011m));
        vendor.Executions.ShouldBe(1);
        string lookup = "GET /v1/usage?session=" + prepared.AttemptId + "&limit=2";
        vendor.Operations.ShouldBe(["POST /v1/chat/completions", lookup, lookup, "GET /v1/requests/req_original"]);
    }

    /// <summary>Credentials arriving after caller cancellation are wiped and cannot start transport.</summary>
    [Fact]
    public async Task AbandonedCredentialResolutionWipesLateKey()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "success");
        using CancellationTokenSource canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var delayed = new InferenceBureauDelayedFixtureCredentials();
        using InferenceBureauHttpAdapter adapter = new(prepared.Route, new InferenceBureauFixtureAuthority(prepared),
            delayed, TimeProvider.System, vendor);
        Task<InferenceBureauOutcomeResult> dispatch = adapter.DispatchAsync(Tenant, prepared, Messages, canceled.Token);
        delayed.Requested.ShouldBeTrue();
        canceled.Cancel();
        (await dispatch).Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);

        byte[] lateKey = DigestKey.ToArray();
        delayed.Completion.SetResult(new InferenceBureauCredential(prepared.Scope, prepared.Policy,
            "fixture-team-a", prepared.DigestKeyVersion, lateKey));
        SpinWait.SpinUntil(() => lateKey.All(static value => value == 0), TimeSpan.FromSeconds(2)).ShouldBeTrue();
        vendor.Operations.ShouldBeEmpty();
    }

    /// <summary>Concurrent first dispatch can claim one externally authorized grant only once.</summary>
    [Fact]
    public async Task ConcurrentFirstDispatchConsumesOnlyOneGrant()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        InferenceBureauFixtureAuthority authority = new(prepared);
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "success");
        using InferenceBureauHttpAdapter first = Create(prepared, authority, vendor);
        using InferenceBureauHttpAdapter second = Create(prepared, authority, vendor);
        CancellationToken token = TestContext.Current.CancellationToken;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<InferenceBureauOutcomeResult> left = DispatchWhenReadyAsync(first);
        Task<InferenceBureauOutcomeResult> right = DispatchWhenReadyAsync(second);
        start.SetResult();

        InferenceBureauOutcomeResult[] results = await Task.WhenAll(left, right);
        results.Count(result => result.Outcome == InferenceBureauOutcome.SucceededOutputUnavailable).ShouldBe(1);
        results.Count(result => result.Outcome == InferenceBureauOutcome.NotDispatched).ShouldBe(1);
        vendor.Executions.ShouldBe(1);

        async Task<InferenceBureauOutcomeResult> DispatchWhenReadyAsync(InferenceBureauHttpAdapter adapter)
        {
            await start.Task;
            return await adapter.DispatchAsync(Tenant, prepared, Messages, token);
        }
    }

    /// <summary>An acknowledgement returning exactly at the exclusive deadline cannot start a POST.</summary>
    [Fact]
    public async Task ClaimAcknowledgementAtExpiryDoesNotStartTransport()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        InferenceBureauFixtureClock clock = new(DateTimeOffset.UtcNow);
        InferenceBureauFixtureAuthority authority = new(prepared, () => clock.Current = prepared.DispatchExpiresAt);
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "success");
        using InferenceBureauHttpAdapter adapter = new(prepared.Route, authority,
            new InferenceBureauFixtureCredentials(prepared, DigestKey), clock, vendor);

        InferenceBureauOutcomeResult result = await adapter.DispatchAsync(Tenant, prepared, Messages, TestContext.Current.CancellationToken);
        result.Outcome.ShouldBe(InferenceBureauOutcome.NotDispatched);
        result.Usage.ShouldBeNull();
        vendor.Operations.ShouldBeEmpty();
    }

    /// <summary>A mismatched receipt cannot release the freshly received output to the transport-local sink.</summary>
    [Fact]
    public async Task ResponseIdentityMismatchDoesNotHandOffOutput()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "wrong-header");
        using InferenceBureauHttpAdapter adapter = Create(prepared, new InferenceBureauFixtureAuthority(prepared), vendor);
        InferenceBureauFixtureOutputConsumer consumer = new();
        InferenceBureauOutcomeResult result = await adapter.DispatchAsync(
            Tenant, prepared, Messages, TestContext.Current.CancellationToken, consumer);

        result.Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);
        result.Usage.ShouldBeNull();
        consumer.Calls.ShouldBe(0);
        vendor.Executions.ShouldBe(1);
        vendor.Operations.Length.ShouldBe(2);
    }

    /// <summary>Absence beyond the vendor key's retention window does not justify resubmission.</summary>
    [Fact]
    public async Task ExpiredVendorIdempotencyWindowDoesNotPermitAnotherPost()
    {
        InferenceBureauPreparedAttempt prepared = Prepared() with
        {
            PreparedAt = DateTimeOffset.UtcNow.AddDays(-2),
            DispatchExpiresAt = DateTimeOffset.UtcNow.AddDays(-2).AddSeconds(30),
        };
        InferenceBureauFixtureAuthority authority = new(prepared);
        CancellationToken token = TestContext.Current.CancellationToken;
        (await authority.TryClaimFirstDispatchAsync(Tenant, prepared, token)).ShouldBeTrue();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "absent");
        using InferenceBureauHttpAdapter adapter = Create(prepared, authority, vendor);

        InferenceBureauOutcomeResult recovery = await adapter.RecoverAsync(
            Tenant, prepared.AttemptId, DateTimeOffset.UtcNow.AddMilliseconds(350), token);
        InferenceBureauOutcomeResult retry = await adapter.DispatchAsync(Tenant, prepared, Messages, token);
        recovery.Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);
        recovery.Usage.ShouldBeNull();
        retry.Outcome.ShouldBe(InferenceBureauOutcome.NotDispatched);
        vendor.Operations.ShouldNotBeEmpty();
        vendor.Operations.ShouldAllBe(static op => op.StartsWith("GET /v1/usage?", StringComparison.Ordinal));
    }

    /// <summary>Preparing a different request or reusing stale or foreign evidence cannot start Provider work.</summary>
    /// <param name="changed">The altered element.</param>
    [Theory]
    [InlineData("body")]
    [InlineData("fingerprint")]
    [InlineData("wire-fingerprint")]
    [InlineData("digest-key")]
    [InlineData("limits")]
    [InlineData("timeout")]
    [InlineData("pricing")]
    [InlineData("data-handling")]
    [InlineData("in-force-newer")]
    [InlineData("in-force-missing")]
    [InlineData("missing-grace")]
    [InlineData("spurious-grace")]
    [InlineData("expired-grace")]
    [InlineData("overlong-grace")]
    [InlineData("changed-grace")]
    [InlineData("legacy-id")]
    [InlineData("uppercase-id")]
    [InlineData("capability")]
    [InlineData("route")]
    [InlineData("policy")]
    [InlineData("admission")]
    [InlineData("admission-fence")]
    [InlineData("output")]
    [InlineData("measured-input")]
    [InlineData("attempt-id")]
    [InlineData("stale")]
    [InlineData("tenant")]
    [InlineData("credential")]
    public async Task ChangedStaleOrForeignInputsRefuseWithoutProviderIo(string changed)
    {
        InferenceBureauPreparedAttempt original = Prepared();
        if (changed == "changed-grace")
        {
            original = original with { InForceDataHandlingVersion = 1, GraceExpiresAt = original.DispatchExpiresAt.AddDays(1) };
        }

        InferenceBureauPreparedAttempt proposed = changed switch
        {
            "fingerprint" => original with { PreparedFingerprint = new string('F', 64) },
            "wire-fingerprint" => original with { WireFingerprint = new string('F', 64) },
            "limits" => original with { Route = original.Route with { ContextLimit = 999 } },
            "timeout" => original with { Route = original.Route with { Timeout = TimeSpan.FromSeconds(1) } },
            "pricing" => original with { Route = original.Route with { PricingVersion = 2 } },
            "data-handling" => original with { Route = original.Route with { CurrentDataHandlingVersion = 3 } },
            "capability" => original with { Route = original.Route with { CapabilityVersion = 2 } },
            "route" => original with { Route = original.Route with { UpstreamProvider = "other" } },
            "policy" => original with { Policy = original.Policy with { VendorCatalogVersion = 99 } },
            "in-force-newer" => original with { InForceDataHandlingVersion = 3 },
            "in-force-missing" => original with { InForceDataHandlingVersion = 0 },
            "missing-grace" => original with { InForceDataHandlingVersion = 1 },
            "spurious-grace" => original with { GraceExpiresAt = original.DispatchExpiresAt },
            "expired-grace" => original with { InForceDataHandlingVersion = 1, GraceExpiresAt = original.PreparedAt.AddSeconds(1) },
            "overlong-grace" => original with { InForceDataHandlingVersion = 1, GraceExpiresAt = original.PreparedAt.AddDays(31) },
            "changed-grace" => original with { GraceExpiresAt = original.GraceExpiresAt!.Value.AddSeconds(1) },
            "legacy-id" => original with { AttemptId = "Attempt_Verbatim.123:4" },
            "uppercase-id" => original with { AttemptId = original.AttemptId.ToUpperInvariant() },
            "admission" => original with { AdmissionId = "other" },
            "admission-fence" => original with { AdmissionFence = 2 },
            "output" => original with { MaxOutputTokens = 19 },
            "measured-input" => original with { MeasuredInputTokens = 11 },
            "attempt-id" => original with { AttemptId = new string('b', 64) },
            "stale" => original with { DispatchExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1) },
            "tenant" => original with { Scope = original.Scope with { TenantId = "tenant-b" } },
            _ => original,
        };
        ImmutableArray<InferenceBureauMessage> messages = changed == "body"
            ? [new(InferenceBureauRole.User, "changed-private-message")]
            : Messages;
        // These malformed combinations must fail locally, even if an external authority were configured to accept them.
        InferenceBureauPreparedAttempt authorityEvidence = changed is "in-force-newer" or "in-force-missing" or "missing-grace"
            or "spurious-grace" or "expired-grace" or "overlong-grace" or "legacy-id" or "uppercase-id" ? proposed : original;
        using InferenceBureauFixtureVendor vendor = new(original, Body, "success");
        using InferenceBureauHttpAdapter adapter = new(original.Route, new InferenceBureauFixtureAuthority(authorityEvidence),
            new InferenceBureauFixtureCredentials(authorityEvidence, DigestKey, changed == "credential", changed == "digest-key"),
            TimeProvider.System, vendor);
        InferenceBureauOutcomeResult result = await adapter.DispatchAsync(
            Tenant, proposed, messages, TestContext.Current.CancellationToken);

        result.Outcome.ShouldBe(InferenceBureauOutcome.NotDispatched);
        result.Usage.ShouldBeNull();
        vendor.Operations.ShouldBeEmpty();
    }

    /// <summary>Only unique, exactly matching terminal, metered evidence may support a known verdict.</summary>
    /// <param name="behavior">The vendor's response mutation.</param>
    [Theory]
    [InlineData("absent")]
    [InlineData("pending")]
    [InlineData("duplicate-row")]
    [InlineData("paginated")]
    [InlineData("duplicate-json")]
    [InlineData("foreign-row")]
    [InlineData("wrong-receipt")]
    [InlineData("wrong-session")]
    [InlineData("wrong-route")]
    [InlineData("wrong-pricing")]
    [InlineData("wrong-charge")]
    [InlineData("inconsistent-total")]
    [InlineData("future-terminal")]
    [InlineData("duplicate-execution")]
    [InlineData("duplicate-metering")]
    public async Task UnprovenReceiptReturnsIndeterminateWithoutBillingOrRedispatch(string behavior)
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        InferenceBureauFixtureAuthority authority = new(prepared);
        CancellationToken token = TestContext.Current.CancellationToken;
        (await authority.TryClaimFirstDispatchAsync(Tenant, prepared, token)).ShouldBeTrue();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, behavior);
        using InferenceBureauHttpAdapter adapter = Create(prepared, authority, vendor);
        InferenceBureauOutcomeResult result = await adapter.RecoverAsync(
            Tenant, prepared.AttemptId, DateTimeOffset.UtcNow.AddMilliseconds(350), token);

        result.Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);
        result.Usage.ShouldBeNull();
        vendor.Operations.ShouldNotBeEmpty();
        string lookup = "GET /v1/usage?session=" + Uri.EscapeDataString(prepared.AttemptId) + "&limit=2";
        vendor.Operations[0].ShouldBe(lookup);
        if (behavior is "wrong-receipt" or "wrong-session" or "wrong-route" or "wrong-pricing"
            or "wrong-charge" or "inconsistent-total" or "duplicate-execution" or "duplicate-metering")
        {
            vendor.Operations.ShouldBe([lookup, "GET /v1/requests/req_original"]);
        }
        else
        {
            vendor.Operations.ShouldAllBe(op => op == lookup);
        }

        vendor.Executions.ShouldBe(0);
    }

    /// <summary>The adapter doesn't look up another tenant's claimed attempt or infer zero from missing evidence.</summary>
    [Fact]
    public async Task RecoveryRefusesCrossTenantAndExpiredRequestBeforeTransport()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        InferenceBureauFixtureAuthority authority = new(prepared);
        CancellationToken token = TestContext.Current.CancellationToken;
        (await authority.TryClaimFirstDispatchAsync(Tenant, prepared, token)).ShouldBeTrue();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "success");
        using InferenceBureauHttpAdapter adapter = Create(prepared, authority, vendor);

        InferenceBureauOutcomeResult wrongTenant = await adapter.RecoverAsync(
            "tenant-b", prepared.AttemptId, DateTimeOffset.UtcNow.AddSeconds(1), token);
        InferenceBureauOutcomeResult stale = await adapter.RecoverAsync(
            Tenant, prepared.AttemptId, DateTimeOffset.UtcNow, token);

        wrongTenant.Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);
        wrongTenant.Usage.ShouldBeNull();
        stale.Outcome.ShouldBe(InferenceBureauOutcome.Indeterminate);
        stale.Usage.ShouldBeNull();
        vendor.Operations.ShouldBeEmpty();
    }

    /// <summary>Vendor failures with explicit final usage preserve cost but redact the raw error.</summary>
    [Fact]
    public async Task ConfirmedFailurePreservesUsageWithoutLeakingError()
    {
        InferenceBureauPreparedAttempt prepared = Prepared();
        InferenceBureauFixtureAuthority authority = new(prepared);
        CancellationToken token = TestContext.Current.CancellationToken;
        (await authority.TryClaimFirstDispatchAsync(Tenant, prepared, token)).ShouldBeTrue();
        using InferenceBureauFixtureVendor vendor = new(prepared, Body, "confirmed-failure");
        using InferenceBureauHttpAdapter adapter = Create(prepared, authority, vendor);

        InferenceBureauOutcomeResult result = await adapter.RecoverAsync(
            Tenant, prepared.AttemptId, DateTimeOffset.UtcNow.AddSeconds(1), token);

        result.Outcome.ShouldBe(InferenceBureauOutcome.FailedWithConfirmedUsage);
        result.Usage.ShouldBe(new InferenceBureauUsage(12, 9, 1, 2, 0.0011m));
        JsonSerializer.Serialize(result).ShouldNotContain("fixture");
    }

    private static InferenceBureauHttpAdapter Create(
        InferenceBureauPreparedAttempt prepared, InferenceBureauFixtureAuthority authority, InferenceBureauFixtureVendor vendor)
        => new(prepared.Route, authority, new InferenceBureauFixtureCredentials(prepared, DigestKey), TimeProvider.System, vendor);

    private static InferenceBureauPreparedAttempt Prepared()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            new(Tenant, "vendor-team-a", "prj_fixture", "env_fixture", "key_fixture"),
            new("openai/qualification-fixture", "openai", 1, 1, 2, 100, 25, 4096, 0.1m, TimeSpan.FromSeconds(5)),
            2, null,
            new(2, 3, 4, 5, "pricing-fixture", 10, true, true),
            "admission-fixture", 1, 12, 20, new string('A', 64), 1,
            Convert.ToHexString(HMACSHA256.HashData(DigestKey, Encoding.UTF8.GetBytes("agents/inference-bureau/chat-completions/v1\0" + Body))),
            now.AddSeconds(-2), now.AddSeconds(10));
    }
}
