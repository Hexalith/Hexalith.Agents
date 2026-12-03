using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Hexalith.Agents.Server.Ports.InferenceBureau;

using Shouldly;

namespace Hexalith.Agents.Server.Tests.InferenceBureau;

internal sealed class InferenceBureauFixtureVendor(
    InferenceBureauPreparedAttempt attempt,
    string expectedBody,
    string behavior) : HttpMessageHandler
{
    private const string RequestId = "req_original";
    private const string GenerationId = "gen_original";
    private const string Sensitive = "fixture-poison-output-or-error";
    private int _executions;
    private int _usageReads;
    private readonly ConcurrentQueue<string> _operations = new();

    internal int Executions => Volatile.Read(ref _executions);

    internal string[] Operations => _operations.ToArray();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.RequestUri!.GetLeftPart(UriPartial.Authority).ShouldBe("https://api.inferencebureau.com");
        request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        string path = request.RequestUri.PathAndQuery;
        _operations.Enqueue(request.Method.Method + " " + path);
        if (request.Headers.Authorization.Parameter != "fixture-team-a")
        {
            // Access control intentionally models separate vendor teams, not project-key filtering.
            return request.Method == HttpMethod.Get && request.RequestUri.AbsolutePath == "/v1/usage"
                ? Json(new JsonObject { ["data"] = new JsonArray(), ["has_more"] = false, ["next_cursor"] = null })
                : new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        if (request.Method == HttpMethod.Post)
        {
            path.ShouldBe("/v1/chat/completions");
            request.Headers.GetValues("Idempotency-Key").ShouldBe([attempt.AttemptId]);
            request.Headers.GetValues("ib-session").ShouldBe([attempt.AttemptId]);
            request.Headers.GetValues("X-Client-Request-ID").ShouldBe([attempt.AttemptId]);
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            body.ShouldBe(expectedBody);
            Interlocked.Increment(ref _executions);

            if (behavior == "post-lost")
            {
                throw new HttpRequestException(Sensitive);
            }

            HttpResponseMessage response = Json(new JsonObject
            {
                ["id"] = behavior == "wrong-output-generation" ? "gen_foreign" : GenerationId,
                ["object"] = "chat.completion",
                ["model"] = attempt.Route.Model,
                ["choices"] = new JsonArray(new JsonObject
                {
                    ["finish_reason"] = "stop",
                    ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = Sensitive },
                }),
            });
            response.Headers.Add("X-Request-ID", behavior == "wrong-header" ? "req_conflicting" : RequestId);
            return response;
        }

        request.Method.ShouldBe(HttpMethod.Get);
        JsonObject usage = new()
        {
            ["prompt_tokens"] = 12, ["completion_tokens"] = 9, ["reasoning_tokens"] = 1, ["cached_tokens"] = 2,
        };
        JsonObject cost = new()
        {
            ["upstream_cost"] = "0.001", ["platform_fee"] = "0.0001", ["customer_charge"] = "0.0011",
        };
        string state = behavior == "confirmed-failure" ? "failed" : "succeeded";
        string? error = behavior == "confirmed-failure" ? Sensitive : null;
        JsonObject row = new()
        {
            ["id"] = RequestId, ["endpoint"] = "chat.completions", ["session_id"] = attempt.AttemptId,
            ["created_at"] = attempt.PreparedAt.UtcDateTime,
            ["completed_at"] = attempt.PreparedAt.AddSeconds(behavior == "future-terminal" ? 5 : 1).UtcDateTime,
            ["project_id"] = attempt.Scope.ProjectId, ["environment_id"] = attempt.Scope.EnvironmentId,
            ["api_key_id"] = attempt.Scope.SubmissionKeyId, ["model_requested"] = attempt.Route.Model,
            ["transport_state"] = state, ["billing_state"] = "settled", ["error_code"] = error,
        };

        if (behavior == "inconsistent-total")
        {
            cost["customer_charge"] = "0.0012";
        }

        if (request.RequestUri.AbsolutePath == "/v1/usage")
        {
            int read = Interlocked.Increment(ref _usageReads);
            path.ShouldBe("/v1/usage?session=" + Uri.EscapeDataString(attempt.AttemptId) + "&limit=2");
            row["model"] = attempt.Route.Model;
            row["provider"] = attempt.Route.UpstreamProvider;
            row["usage"] = usage;
            row["cost"] = cost;
            if (behavior == "pending" || (behavior == "pending-then-settled" && read == 1))
            {
                row["transport_state"] = "dispatching";
                row["billing_state"] = "awaiting_usage";
                row["completed_at"] = null;
                row["usage"] = null;
                row["cost"] = null;
            }

            if (behavior == "foreign-row")
            {
                row["project_id"] = "prj_foreign";
            }

            if (behavior == "duplicate-json")
            {
                // Last-value parsing would see a valid settled row and proceed to a matching receipt.
                string duplicate = "{\"data\":[],\"data\":[" + row.ToJsonString() + "],\"has_more\":false,\"next_cursor\":null}";
                return JsonText(duplicate);
            }

            return Json(new JsonObject
            {
                ["data"] = behavior switch
                {
                    "absent" => new JsonArray(),
                    "duplicate-row" => new JsonArray(row, row.DeepClone()),
                    _ => new JsonArray(row),
                },
                ["has_more"] = behavior == "paginated",
                ["next_cursor"] = behavior == "paginated" ? "cursor" : null,
            });
        }

        path.ShouldBe("/v1/requests/" + RequestId);
        row["model_actual"] = attempt.Route.Model;
        row["provider_actual"] = behavior == "wrong-route" ? "fallback" : attempt.Route.UpstreamProvider;
        row["routing_mode"] = "explicit";
        row["data_rules"] = new JsonObject { ["require_zdr"] = true, ["require_no_training"] = true };
        row["versions"] = new JsonObject
        {
            ["policy"] = new JsonObject { ["organization"] = 2, ["project"] = 3, ["environment"] = 4, ["key"] = 5 },
            ["price_plan"] = behavior == "wrong-pricing" ? "other" : "pricing-fixture",
            ["catalog"] = 10,
        };
        JsonObject upstream = new()
        {
            ["ordinal"] = 0, ["operation"] = "execute", ["model"] = attempt.Route.Model,
            ["provider"] = attempt.Route.UpstreamProvider, ["state"] = state, ["generation_id"] = GenerationId,
            ["error"] = error, ["upstream_status"] = error is null ? 200 : 502, ["streamed"] = false,
            ["started_at"] = attempt.PreparedAt.UtcDateTime, ["ended_at"] = attempt.PreparedAt.AddSeconds(1).UtcDateTime,
        };
        row["attempts"] = behavior == "duplicate-execution"
            ? new JsonArray(upstream, upstream.DeepClone())
            : new JsonArray(upstream);
        usage["generation_id"] = GenerationId;
        usage["operation"] = "execute";
        usage["finish_reason"] = behavior == "wrong-output-finish" ? "length" : "stop";
        row["usage"] = behavior == "duplicate-metering" ? new JsonArray(usage, usage.DeepClone()) : new JsonArray(usage);
        cost["status"] = "final";
        row["cost"] = cost;
        row["unrecognized_private_content"] = Sensitive;
        if (behavior == "wrong-receipt")
        {
            row["id"] = "req_foreign";
        }

        if (behavior == "wrong-session")
        {
            row["session_id"] = "foreign-attempt";
        }

        if (behavior == "wrong-charge")
        {
            cost["customer_charge"] = "0.0022";
        }

        return Json(row);
    }

    private static HttpResponseMessage Json(JsonObject json)
        => JsonText(json.ToJsonString());

    private static HttpResponseMessage JsonText(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    // The test owns a vendor fixture across adapter restart. Disposing an adapter does not erase the vendor.
    protected override void Dispose(bool disposing)
    {
    }
}
