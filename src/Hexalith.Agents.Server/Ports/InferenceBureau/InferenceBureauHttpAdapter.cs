using System.Collections.Immutable;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Isolated qualification transport. It is not the runtime generation port and owns no durable state.</summary>
internal sealed class InferenceBureauHttpAdapter : IDisposable
{
    private static readonly Uri VendorOrigin = new("https://api.inferencebureau.com/");
    private static readonly TimeSpan VendorTimeout = TimeSpan.FromSeconds(240);
    private static readonly TimeSpan DataHandlingGrace = TimeSpan.FromDays(30);
    private static readonly TimeSpan LookupInterval = TimeSpan.FromMilliseconds(250);
    private static readonly InferenceBureauOutcomeResult Indeterminate = new(InferenceBureauOutcome.Indeterminate);
    private static readonly InferenceBureauOutcomeResult NotDispatched = new(InferenceBureauOutcome.NotDispatched);
    private readonly InferenceBureauRoute _route;
    private readonly IInferenceBureauAttemptAuthority _authority;
    private readonly IInferenceBureauCredentialSource _credentials;
    private readonly TimeProvider _clock;
    private readonly HttpClient _client;

    /// <summary>Creates the isolated fixed-origin vendor transport.</summary>
    /// <param name="route">The single pinned route and authorized capability envelope.</param>
    /// <param name="authority">The trusted external first-dispatch and recovery authority.</param>
    /// <param name="credentials">The trusted tenant-scoped credential resolver.</param>
    /// <param name="clock">The trusted clock.</param>
    internal InferenceBureauHttpAdapter(
        InferenceBureauRoute route,
        IInferenceBureauAttemptAuthority authority,
        IInferenceBureauCredentialSource credentials,
        TimeProvider clock)
        : this(route, authority, credentials, clock, new SocketsHttpHandler
        {
            ActivityHeadersPropagator = null,
            AllowAutoRedirect = false,
            MaxResponseDrainSize = 0,
            UseCookies = false,
            UseProxy = false,
        })
    {
    }

    /// <summary>Creates an isolated transport over a deterministic test handler. Never use a retry handler.</summary>
    /// <param name="route">The single pinned route and authorized capability envelope.</param>
    /// <param name="authority">The trusted external first-dispatch and recovery authority.</param>
    /// <param name="credentials">The trusted tenant-scoped credential resolver.</param>
    /// <param name="clock">The trusted clock.</param>
    /// <param name="handler">The fixture handler, owned by this adapter.</param>
    internal InferenceBureauHttpAdapter(
        InferenceBureauRoute route,
        IInferenceBureauAttemptAuthority authority,
        IInferenceBureauCredentialSource credentials,
        TimeProvider clock,
        HttpMessageHandler handler)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(credentials);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(handler);
        _route = route;
        _authority = authority;
        _credentials = credentials;
        _clock = clock;
        _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>Consumes the exact external first-dispatch authority and sends at most one prepared POST.</summary>
    /// <param name="authenticatedTenantId">The caller tenant from outside the adapter, never request content.</param>
    /// <param name="attempt">The exact authorized attempt descriptor.</param>
    /// <param name="messages">Transient prepared message content that must match the authorized fingerprint.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <param name="outputConsumer">Optional transport-local handoff for a verified fresh response.</param>
    /// <returns>A safe outcome. A failed or lost acknowledgement cannot authorize another submission.</returns>
    internal async Task<InferenceBureauOutcomeResult> DispatchAsync(
        string authenticatedTenantId,
        InferenceBureauPreparedAttempt attempt,
        ImmutableArray<InferenceBureauMessage> messages,
        CancellationToken cancellationToken = default,
        IInferenceBureauOutputConsumer? outputConsumer = null)
    {
        if (!IsValid(authenticatedTenantId, attempt)
            || !CanStart(attempt, cancellationToken))
        {
            return NotDispatched;
        }

        DateTimeOffset expiresAt = attempt.GraceExpiresAt is { } grace && grace < attempt.DispatchExpiresAt
            ? grace
            : attempt.DispatchExpiresAt;
        TimeSpan dispatchWindow = expiresAt - _clock.GetUtcNow();
        if (dispatchWindow <= TimeSpan.Zero)
        {
            return NotDispatched;
        }

        using CancellationTokenSource timer = new(attempt.Route.Timeout, _clock);
        using CancellationTokenSource operation = CancellationTokenSource.CreateLinkedTokenSource(timer.Token, cancellationToken);
        using CancellationTokenSource authorityExpiry = new(
            dispatchWindow < attempt.Route.Timeout ? dispatchWindow : attempt.Route.Timeout, _clock);
        using CancellationTokenSource submission = CancellationTokenSource.CreateLinkedTokenSource(operation.Token, authorityExpiry.Token);
        CancellationToken token = submission.Token;
        try
        {
            using InferenceBureauWireBody? body = InferenceBureauWireBody.Create(_route, attempt.MaxOutputTokens, messages);
            if (body is null || !CanStart(attempt, token))
            {
                return NotDispatched;
            }

            using InferenceBureauCredential? credential = await ResolveCredentialAsync(attempt, forDispatch: true, token)
                .ConfigureAwait(false);
            if (!CredentialMatches(credential, attempt) || credential!.DigestKeyVersion != attempt.DigestKeyVersion
                || credential.DigestKey.Length < 32 || !body.MatchesFingerprint(credential.DigestKey, attempt.WireFingerprint)
                || !CanStart(attempt, token))
            {
                return NotDispatched;
            }

            bool claimed = await _authority.TryClaimFirstDispatchAsync(authenticatedTenantId, attempt, token)
                .WaitAsync(token).ConfigureAwait(false);
            if (!claimed || !CanStart(attempt, token))
            {
                return NotDispatched;
            }

            string? requestId;
            (string Text, string GenerationId, string FinishReason)? output = null;
            using (HttpRequestMessage request = CreateRequest(HttpMethod.Post, "v1/chat/completions", credential!))
            {
                request.Headers.Add("Idempotency-Key", attempt.AttemptId);
                request.Headers.Add("ib-session", attempt.AttemptId);
                request.Headers.Add("X-Client-Request-ID", attempt.AttemptId);
                request.Content = body;
                if (!CanStart(attempt, token))
                {
                    return NotDispatched;
                }

                using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
                    .ConfigureAwait(false);
                requestId = response.Headers.TryGetValues("X-Request-ID", out IEnumerable<string>? ids)
                    ? SingleIdOrNull(ids)
                    : null;
                if (!response.IsSuccessStatusCode || requestId is null || response.Headers.Contains("ib-fallback-model"))
                {
                    return Indeterminate;
                }

                // Never inspect error bodies. A fresh success body is consumed only by the optional local sink.
                if (outputConsumer is not null)
                {
                    output = await ReadOutputAsync(response, attempt, operation.Token).ConfigureAwait(false);
                }
            }

            token = operation.Token;
            var (result, generationId, finishReason) = await ResolveAsync(attempt, credential!, requestId, token).ConfigureAwait(false);
            if (result.Outcome == InferenceBureauOutcome.SucceededOutputUnavailable && output is { } fresh
                && fresh.GenerationId == generationId && fresh.FinishReason == finishReason && !token.IsCancellationRequested)
            {
                try
                {
                    await outputConsumer!.ConsumeAsync(fresh.Text, token).WaitAsync(token).ConfigureAwait(false);
                    if (!token.IsCancellationRequested)
                    {
                        return result with { Outcome = InferenceBureauOutcome.SucceededOutputDelivered };
                    }
                }
                catch (Exception)
                {
                    // Failure of the transport-local handoff does not erase confirmed usage.
                }
            }

            return result;
        }
        catch (Exception)
        {
            // Neither vendor errors nor callback exceptions may carry diagnostics across this boundary.
            return Indeterminate;
        }
    }

    /// <summary>Resolves the original authorized attempt through read-only usage and receipt requests.</summary>
    /// <param name="authenticatedTenantId">The trusted caller tenant.</param>
    /// <param name="attemptId">The original attempt identity.</param>
    /// <param name="deadline">The exclusive caller recovery deadline, capped by the pinned timeout for this call.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The corroborated safe outcome and usage, or Indeterminate without any inferred billing or release.</returns>
    internal async Task<InferenceBureauOutcomeResult> RecoverAsync(
        string authenticatedTenantId,
        string attemptId,
        DateTimeOffset deadline,
        CancellationToken cancellationToken = default)
    {
        TimeSpan remaining = deadline - _clock.GetUtcNow();
        if (!ValidRoute(_route) || !InferenceBureauEvidence.IsIdentifier(authenticatedTenantId)
            || !InferenceBureauEvidence.IsAttemptId(attemptId) || remaining <= TimeSpan.Zero
            || cancellationToken.IsCancellationRequested)
        {
            return Indeterminate;
        }

        using CancellationTokenSource timer = new(remaining < _route.Timeout ? remaining : _route.Timeout, _clock);
        using CancellationTokenSource operation = CancellationTokenSource.CreateLinkedTokenSource(timer.Token, cancellationToken);
        CancellationToken token = operation.Token;
        try
        {
            InferenceBureauPreparedAttempt? attempt = await _authority.ReadClaimedAttemptAsync(authenticatedTenantId, attemptId, token)
                .WaitAsync(token).ConfigureAwait(false);
            if (attempt is null || attempt.AttemptId != attemptId || !IsValid(authenticatedTenantId, attempt)
                || _clock.GetUtcNow() < attempt.PreparedAt || _clock.GetUtcNow() >= deadline || token.IsCancellationRequested)
            {
                return Indeterminate;
            }

            using InferenceBureauCredential? credential = await ResolveCredentialAsync(attempt, forDispatch: false, token)
                .ConfigureAwait(false);
            if (!CredentialMatches(credential, attempt) || _clock.GetUtcNow() >= deadline || token.IsCancellationRequested)
            {
                return Indeterminate;
            }

            var (result, _, _) = await ResolveAsync(attempt, credential!, expectedRequestId: null, token).ConfigureAwait(false);
            return _clock.GetUtcNow() < deadline && !token.IsCancellationRequested ? result : Indeterminate;
        }
        catch (Exception)
        {
            return Indeterminate;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _client.Dispose();

    private async Task<InferenceBureauCredential?> ResolveCredentialAsync(
        InferenceBureauPreparedAttempt attempt, bool forDispatch, CancellationToken token)
    {
        Task<InferenceBureauCredential?> pending = _credentials.ResolveAsync(attempt, forDispatch, token);
        try
        {
            return await pending.WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // WaitAsync can lose the race to a non-cooperative resolver. It no longer owns that result.
            _ = DisposeLateCredentialAsync(pending);
            throw;
        }
    }

    private static async Task DisposeLateCredentialAsync(Task<InferenceBureauCredential?> pending)
    {
        try
        {
            (await pending.ConfigureAwait(false))?.Dispose();
        }
        catch (Exception)
        {
            // Observe late resolver failures without exposing diagnostics.
        }
    }

    private static string? SingleIdOrNull(IEnumerable<string> values)
    {
        using IEnumerator<string> ids = values.GetEnumerator();
        if (!ids.MoveNext() || !InferenceBureauEvidence.IsRequestId(ids.Current))
        {
            return null;
        }

        string value = ids.Current;
        return ids.MoveNext() ? null : value;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string uri, InferenceBureauCredential credential)
    {
        HttpRequestMessage request = new(method, new Uri(VendorOrigin, uri))
        {
            Version = HttpVersion.Version11,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
        };
        request.Headers.ConnectionClose = true;
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credential.Bearer);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    private static bool ValidRoute(InferenceBureauRoute route)
        => route.Model is { Length: > 0 and <= 128 }
            && !route.Model.StartsWith("org/", StringComparison.OrdinalIgnoreCase)
            && route.Model.Split('/') is [var family, var model]
            && InferenceBureauEvidence.IsIdentifier(family) && InferenceBureauEvidence.IsIdentifier(model)
            && InferenceBureauEvidence.IsIdentifier(route.UpstreamProvider)
            && route.CapabilityVersion > 0 && route.PricingVersion > 0 && route.CurrentDataHandlingVersion > 0
            && route.ContextLimit > 0 && route.OutputLimit > 0 && route.OutputLimit < route.ContextLimit
            && route.RequestByteLimit is > 0 and <= 1_048_576
            && route.ChargeLimitUsd > 0
            && route.Timeout > TimeSpan.Zero && route.Timeout <= VendorTimeout;

    private static bool CredentialMatches(InferenceBureauCredential? credential, InferenceBureauPreparedAttempt attempt)
        => credential is not null
            && credential.Scope == attempt.Scope
            && credential.Policy == attempt.Policy
            && credential.Bearer is { Length: > 0 and <= 512 }
            && credential.Bearer.All(static character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-');

    private bool IsValid(string authenticatedTenantId, InferenceBureauPreparedAttempt? attempt)
        => attempt is not null && ValidRoute(_route) && attempt.Route == _route
            && InferenceBureauEvidence.IsAttemptId(attempt.AttemptId)
            && InferenceBureauEvidence.IsIdentifier(authenticatedTenantId)
            && attempt.Scope is { } scope && scope.TenantId == authenticatedTenantId
            && InferenceBureauEvidence.IsIdentifier(scope.TeamId)
            && InferenceBureauEvidence.IsIdentifier(scope.ProjectId)
            && InferenceBureauEvidence.IsIdentifier(scope.EnvironmentId)
            && InferenceBureauEvidence.IsIdentifier(scope.SubmissionKeyId)
            && attempt.Policy is { } pin
            && pin.OrganizationVersion > 0 && pin.ProjectVersion > 0 && pin.EnvironmentVersion != 0 && pin.KeyVersion != 0
            && InferenceBureauEvidence.IsIdentifier(pin.VendorPricePlan) && pin.VendorCatalogVersion > 0
            && InferenceBureauEvidence.IsIdentifier(attempt.AdmissionId) && attempt.AdmissionFence > 0
            && attempt.MaxOutputTokens > 0 && attempt.MaxOutputTokens <= _route.OutputLimit
            && attempt.MeasuredInputTokens > 0 && (long)attempt.MeasuredInputTokens + attempt.MaxOutputTokens <= _route.ContextLimit
            && attempt.DigestKeyVersion > 0
            && attempt.PreparedFingerprint is { Length: 64 } && attempt.PreparedFingerprint.All(static c => char.IsAsciiHexDigit(c))
            && attempt.WireFingerprint is { Length: 64 } && attempt.WireFingerprint.All(static c => char.IsAsciiHexDigit(c))
            && attempt.PreparedAt != default && attempt.DispatchExpiresAt > attempt.PreparedAt
            && attempt.InForceDataHandlingVersion > 0
            && (attempt.InForceDataHandlingVersion == _route.CurrentDataHandlingVersion
                ? attempt.GraceExpiresAt is null
                : attempt.InForceDataHandlingVersion < _route.CurrentDataHandlingVersion
                    && attempt.GraceExpiresAt is { } grace && grace > attempt.PreparedAt
                    && grace - attempt.PreparedAt <= DataHandlingGrace);

    private bool CanStart(InferenceBureauPreparedAttempt attempt, CancellationToken token)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        return !token.IsCancellationRequested && attempt.PreparedAt <= now && now < attempt.DispatchExpiresAt
            && (attempt.GraceExpiresAt is not { } grace || now < grace);
    }

    private async Task<(InferenceBureauOutcomeResult Result, string? GenerationId, string? FinishReason)> ResolveAsync(
        InferenceBureauPreparedAttempt attempt,
        InferenceBureauCredential credential,
        string? expectedRequestId,
        CancellationToken token)
    {
        // Do not filter by state, project, model, or endpoint: conflicting rows in this account must not be hidden.
        string usagePath = $"v1/usage?session={Uri.EscapeDataString(attempt.AttemptId)}&limit=2";
        while (!token.IsCancellationRequested)
        {
            var result = await ReadEvidenceOnceAsync(attempt, credential, expectedRequestId, usagePath, token)
                .ConfigureAwait(false);
            if (result is not null)
            {
                return token.IsCancellationRequested ? (Indeterminate, null, null) : result.Value;
            }

            await Task.Delay(LookupInterval, _clock, token).ConfigureAwait(false);
        }

        return (Indeterminate, null, null);
    }

    private async Task<(InferenceBureauOutcomeResult Result, string? GenerationId, string? FinishReason)?> ReadEvidenceOnceAsync(
        InferenceBureauPreparedAttempt attempt,
        InferenceBureauCredential credential,
        string? expectedRequestId,
        string usagePath,
        CancellationToken token)
    {
        using JsonDocument? usage = await ReadJsonAsync(usagePath, credential, token).ConfigureAwait(false);
        if (usage is null)
        {
            return (Indeterminate, null, null);
        }

        JsonElement list = InferenceBureauEvidence.Property(usage.RootElement, "data");
        if (InferenceBureauEvidence.Property(usage.RootElement, "has_more").ValueKind != JsonValueKind.False
            || InferenceBureauEvidence.Property(usage.RootElement, "next_cursor").ValueKind != JsonValueKind.Null
            || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > 1)
        {
            return (Indeterminate, null, null);
        }

        if (list.GetArrayLength() == 0)
        {
            return null;
        }

        JsonElement row = list[0];
        string? requestId = InferenceBureauEvidence.Text(row, "id");
        bool? isReady = InferenceBureauEvidence.IsReady(row, attempt, _clock.GetUtcNow());
        if (!InferenceBureauEvidence.IsRequestId(requestId) || (expectedRequestId is not null && requestId != expectedRequestId)
            || isReady is null)
        {
            return (Indeterminate, null, null);
        }

        if (!isReady.Value)
        {
            return null;
        }

        using JsonDocument? receipt = await ReadJsonAsync($"v1/requests/{Uri.EscapeDataString(requestId!)}", credential, token)
            .ConfigureAwait(false);
        return receipt is null
            ? (Indeterminate, null, null)
            : InferenceBureauEvidence.Match(row, receipt.RootElement, attempt, _clock.GetUtcNow()) ?? (Indeterminate, null, null);
    }

    private static async Task<(string Text, string GenerationId, string FinishReason)?> ReadOutputAsync(
        HttpResponseMessage response,
        InferenceBureauPreparedAttempt attempt,
        CancellationToken token)
    {
        try
        {
            using JsonDocument? body = await ReadBoundedJsonAsync(response, attempt.Route.RequestByteLimit, token).ConfigureAwait(false);
            if (body is null
                || InferenceBureauEvidence.Text(body.RootElement, "object") != "chat.completion"
                || InferenceBureauEvidence.Text(body.RootElement, "model") != attempt.Route.Model
                || InferenceBureauEvidence.Property(body.RootElement, "choices") is not { ValueKind: JsonValueKind.Array } choices
                || choices.GetArrayLength() != 1
                || InferenceBureauEvidence.Text(choices[0], "finish_reason") != "stop"
                || InferenceBureauEvidence.Text(body.RootElement, "id") is not { } generationId
                || !InferenceBureauEvidence.IsIdentifier(generationId))
            {
                return null;
            }

            JsonElement message = InferenceBureauEvidence.Property(choices[0], "message");
            return InferenceBureauEvidence.Text(message, "role") == "assistant"
                && InferenceBureauEvidence.Property(message, "tool_calls").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                && InferenceBureauEvidence.Property(message, "function_call").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
                && InferenceBureauEvidence.Text(message, "content") is { Length: > 0 } text
                ? (text, generationId, InferenceBureauEvidence.Text(choices[0], "finish_reason")!)
                : null;
        }
        catch (Exception)
        {
            // Invalid or unavailable output cannot erase independently confirmed receipt evidence.
            return null;
        }
    }

    private async Task<JsonDocument?> ReadJsonAsync(string path, InferenceBureauCredential credential, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using HttpRequestMessage request = CreateRequest(HttpMethod.Get, path, credential);
        using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        return response.StatusCode == HttpStatusCode.OK
            ? await ReadBoundedJsonAsync(response, 65_536, token).ConfigureAwait(false)
            : null;
    }

    private static async Task<JsonDocument?> ReadBoundedJsonAsync(HttpResponseMessage response, int byteLimit, CancellationToken token)
    {
        if (response.Content.Headers.ContentType?.MediaType != "application/json")
        {
            return null;
        }

        await response.Content.LoadIntoBufferAsync(byteLimit, token).ConfigureAwait(false);
        using Stream body = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(body, new JsonDocumentOptions { MaxDepth = 16, AllowDuplicateProperties = false }, token)
            .ConfigureAwait(false);
    }
}
