using System.Globalization;
using System.Text.Json;

namespace Hexalith.Agents.Server.Ports.InferenceBureau;

/// <summary>Strict comparison of the independent, content-free vendor usage and receipt envelopes.</summary>
internal static class InferenceBureauEvidence
{
    /// <summary>The vendor's receipt name for the pinned chat completions endpoint.</summary>
    internal const string Endpoint = "chat.completions";

    /// <summary>Checks that an identifier can be used without header normalization or path traversal.</summary>
    /// <param name="value">The opaque wire identifier.</param>
    /// <returns>Whether it has the admitted ASCII shape.</returns>
    internal static bool IsIdentifier(string? value)
        => value is { Length: > 0 and <= 128 }
            && char.IsAsciiLetterOrDigit(value[0])
            && value.All(static character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-' or ':');

    /// <summary>Checks the canonical lowercase SHA-256 attempt identity used verbatim on the wire.</summary>
    /// <param name="value">The prepared attempt identifier.</param>
    /// <returns>Whether the exact canonical syntax is present.</returns>
    internal static bool IsAttemptId(string? value)
        => value is { Length: 64 } && value.All(static c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f');

    /// <summary>Checks that the Provider identifier can be used as exactly one receipt path segment.</summary>
    /// <param name="value">The vendor request ID.</param>
    /// <returns>Whether the value is a canonical vendor request ID.</returns>
    internal static bool IsRequestId(string? value)
        => value?.StartsWith("req_", StringComparison.Ordinal) == true && value.Length > 4 && IsIdentifier(value);

    /// <summary>Checks the lookup row for scope and whether it is ready to compare to a receipt.</summary>
    /// <param name="row">The unique lookup row.</param>
    /// <param name="attempt">The original authorized descriptor.</param>
    /// <param name="now">The trusted upper time bound at evidence receipt.</param>
    /// <returns>True when settled, false when plausibly pending, and null for conflicting evidence.</returns>
    internal static bool? IsReady(JsonElement row, InferenceBureauPreparedAttempt attempt, DateTimeOffset now)
    {
        string? state = Text(row, "transport_state");
        string? billing = Text(row, "billing_state");
        if (!MatchesScope(row, attempt, now)
            || Text(row, "model") != attempt.Route.Model
            || Text(row, "provider") is { } provider && provider != attempt.Route.UpstreamProvider)
        {
            return null;
        }

        if (state is "admitted" or "dispatching" or "streaming"
            || billing is "reserved" or "awaiting_usage")
        {
            return false;
        }

        return state is ("succeeded" or "failed")
            && billing == "settled"
            && Text(row, "provider") == attempt.Route.UpstreamProvider
            && Time(row, "completed_at") is { } completedAt && completedAt >= Time(row, "created_at") && completedAt <= now
            ? true
            : null;
    }

    /// <summary>Verifies exact agreement, one upstream execution, policy and independently reported settlement.</summary>
    /// <param name="row">The unique settled lookup row.</param>
    /// <param name="receipt">The receipt at the exact row request ID.</param>
    /// <param name="attempt">The original authorized descriptor.</param>
    /// <param name="now">The trusted upper time bound at evidence receipt.</param>
    /// <returns>The safe outcome and transport-local completion correlation, or null for unproven evidence.</returns>
    internal static (InferenceBureauOutcomeResult Result, string? GenerationId, string? FinishReason)? Match(
        JsonElement row, JsonElement receipt, InferenceBureauPreparedAttempt attempt, DateTimeOffset now)
    {
        string? state = Text(row, "transport_state");
        DateTimeOffset? completedAt = Time(row, "completed_at");
        if (!MatchesScope(receipt, attempt, now)
            || Text(receipt, "id") != Text(row, "id")
            || Time(receipt, "created_at") != Time(row, "created_at")
            || completedAt is null || completedAt > now || Time(receipt, "completed_at") != completedAt
            || Text(receipt, "model_actual") != attempt.Route.Model
            || Text(receipt, "provider_actual") != attempt.Route.UpstreamProvider
            || Text(receipt, "routing_mode") != "explicit"
            || Present(receipt, "alias") || Present(receipt, "selection") || Present(receipt, "mixed_model")
            || Text(receipt, "transport_state") != state
            || Text(receipt, "billing_state") != "settled"
            || !SameStateError(row, receipt, state)
            || !MatchesVersions(receipt, attempt.Policy)
            || !Only(Property(receipt, "attempts"), out JsonElement execution)
            || !Only(Property(receipt, "usage"), out JsonElement metering)
            || Integer(execution, "ordinal") != 0
            || Text(execution, "operation") != "execute"
            || Text(execution, "model") != attempt.Route.Model
            || Text(execution, "provider") != attempt.Route.UpstreamProvider
            || Text(execution, "state") != state
            || Time(execution, "started_at") is not { } startedAt
            || startedAt < Time(row, "created_at")
            || Time(execution, "ended_at") is not { } endedAt || endedAt < startedAt || endedAt > completedAt
            || Property(execution, "streamed").ValueKind != JsonValueKind.False
            || (state == "succeeded" && (Integer(execution, "upstream_status") is < 200 or > 299 or null
                || Property(execution, "error").ValueKind != JsonValueKind.Null))
            || !IsIdentifier(Text(execution, "generation_id"))
            || Text(execution, "generation_id") != Text(metering, "generation_id")
            || Text(metering, "operation") != "execute")
        {
            return null;
        }

        JsonElement receiptCost = Property(receipt, "cost");
        JsonElement rowCost = Property(row, "cost");
        InferenceBureauUsage? rowUsage = ReadUsage(Property(row, "usage"), rowCost, attempt);
        InferenceBureauUsage? receiptUsage = ReadUsage(metering, receiptCost, attempt);
        if (rowUsage is null || rowUsage != receiptUsage
            || Text(receiptCost, "status") != "final"
            || !SameCostComponent(rowCost, receiptCost, "upstream_cost")
            || !SameCostComponent(rowCost, receiptCost, "platform_fee")
            || (Present(row, "customer_charge") && Usd(row, "customer_charge") != rowUsage.ChargeUsd))
        {
            return null;
        }

        return (new(
            state == "succeeded" ? InferenceBureauOutcome.SucceededOutputUnavailable : InferenceBureauOutcome.FailedWithConfirmedUsage,
            receiptUsage), Text(metering, "generation_id"), Text(metering, "finish_reason"));
    }

    /// <summary>Reads an exact JSON member from an object.</summary>
    /// <param name="value">The containing object.</param>
    /// <param name="field">The documented member name.</param>
    /// <returns>The member, or an undefined element.</returns>
    internal static JsonElement Property(JsonElement value, string field)
        => value.ValueKind == JsonValueKind.Object && value.TryGetProperty(field, out JsonElement element) ? element : default;

    /// <summary>Reads a JSON string without coercing other kinds.</summary>
    /// <param name="value">The containing object.</param>
    /// <param name="field">The documented member name.</param>
    /// <returns>The string value or null.</returns>
    internal static string? Text(JsonElement value, string field)
        => Property(value, field) is { ValueKind: JsonValueKind.String } element ? element.GetString() : null;

    private static bool MatchesScope(JsonElement value, InferenceBureauPreparedAttempt attempt, DateTimeOffset now)
        => IsRequestId(Text(value, "id"))
            && Text(value, "session_id") == attempt.AttemptId
            && Text(value, "endpoint") == Endpoint
            && Text(value, "project_id") == attempt.Scope.ProjectId
            && Text(value, "environment_id") == attempt.Scope.EnvironmentId
            && Text(value, "api_key_id") == attempt.Scope.SubmissionKeyId
            && Text(value, "model_requested") == attempt.Route.Model
            && Time(value, "created_at") is { } createdAt
            && createdAt >= attempt.PreparedAt && createdAt <= now && createdAt < attempt.DispatchExpiresAt
            && (attempt.GraceExpiresAt is not { } grace || createdAt < grace);

    private static bool MatchesVersions(JsonElement receipt, InferenceBureauPolicyPin pin)
    {
        JsonElement versions = Property(receipt, "versions");
        JsonElement policy = Property(versions, "policy");
        JsonElement dataRules = Property(receipt, "data_rules");
        return Unsigned(policy, "organization") == pin.OrganizationVersion
            && Unsigned(policy, "project") == pin.ProjectVersion
            && MatchesOptionalVersion(policy, "environment", pin.EnvironmentVersion)
            && MatchesOptionalVersion(policy, "key", pin.KeyVersion)
            && policy.EnumerateObject().All(static entry => entry.Name is "organization" or "project" or "environment" or "key")
            && Text(versions, "price_plan") == pin.VendorPricePlan
            && Unsigned(versions, "catalog") == pin.VendorCatalogVersion
            && Property(dataRules, "require_zdr").ValueKind == (pin.RequireZeroRetention ? JsonValueKind.True : JsonValueKind.False)
            && Property(dataRules, "require_no_training").ValueKind == (pin.RequireNoTraining ? JsonValueKind.True : JsonValueKind.False);
    }

    private static bool MatchesOptionalVersion(JsonElement element, string field, ulong? expected)
        => expected is null
            ? Property(element, field).ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
            : Unsigned(element, field) == expected;

    private static InferenceBureauUsage? ReadUsage(JsonElement usage, JsonElement cost, InferenceBureauPreparedAttempt attempt)
        => Integer(usage, "prompt_tokens") is { } input && input >= 0
            && Integer(usage, "completion_tokens") is { } output && output >= 0 && output <= attempt.MaxOutputTokens
            && (long)input + output <= attempt.Route.ContextLimit
            && Integer(usage, "reasoning_tokens") is { } reasoning && reasoning >= 0 && reasoning <= output
            && Integer(usage, "cached_tokens") is { } cached && cached >= 0 && cached <= input
            && Usd(cost, "customer_charge") is { } charge && charge <= attempt.Route.ChargeLimitUsd
            && Usd(cost, "upstream_cost") is { } upstream && Usd(cost, "platform_fee") is { } fee && charge == upstream + fee
            ? new(input, output, reasoning, cached, charge)
            : null;

    private static bool Only(JsonElement value, out JsonElement element)
    {
        bool unique = value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 1;
        element = unique ? value[0] : default;
        return unique;
    }

    private static bool SameStateError(JsonElement row, JsonElement receipt, string? state)
        => state == "succeeded"
            ? Property(row, "error_code").ValueKind == JsonValueKind.Null && Property(receipt, "error_code").ValueKind == JsonValueKind.Null
            : Text(row, "error_code") is { Length: > 0 } code && Text(receipt, "error_code") == code;

    private static bool Present(JsonElement value, string field)
        => Property(value, field).ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null);

    private static bool SameCostComponent(JsonElement row, JsonElement receipt, string field)
        => Usd(row, field) is { } actual && Usd(receipt, field) == actual;

    private static decimal? Usd(JsonElement element, string field)
        => Text(element, field) is { Length: > 0 and <= 25 } text
            && char.IsAsciiDigit(text[0])
            && text.All(static character => char.IsAsciiDigit(character) || character == '.')
            && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount)
            ? amount
            : null;

    private static int? Integer(JsonElement element, string field)
        => Property(element, field) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out int number) ? number : null;

    private static ulong? Unsigned(JsonElement element, string field)
        => Property(element, field) is { ValueKind: JsonValueKind.Number } value && value.TryGetUInt64(out ulong number) ? number : null;

    private static DateTimeOffset? Time(JsonElement element, string field)
        => Property(element, field) is { ValueKind: JsonValueKind.String } value
            && value.GetString() is { } text && text.EndsWith('Z')
            && value.TryGetDateTimeOffset(out DateTimeOffset time)
            ? time
            : null;
}
