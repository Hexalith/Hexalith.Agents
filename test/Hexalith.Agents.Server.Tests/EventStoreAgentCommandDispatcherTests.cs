namespace Hexalith.Agents.Server.Tests;

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Server.Ports;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;

using NSubstitute;

using Shouldly;

/// <summary>
/// Tests for <see cref="EventStoreAgentCommandDispatcher"/> (Story 5.2 AC1, AC3): the live submit seam that
/// replaced the fail-closed placeholder. It must forward exactly what the orchestration built — including the
/// message id as the idempotency key, so an exact duplicate submission does not append a second event.
/// </summary>
public sealed class EventStoreAgentCommandDispatcherTests
{
    private readonly IEventStoreGatewayClient _gateway = Substitute.For<IEventStoreGatewayClient>();
    private SubmitCommandRequest? _submitted;

    [Fact]
    public async Task The_envelope_is_submitted_with_its_message_id_as_the_idempotency_key()
    {
        CaptureSubmit();

        SubmitCommandResponse receipt = await Dispatcher().DispatchAsync(Envelope(), CancellationToken.None);

        SubmitCommandRequest request = _submitted.ShouldNotBeNull();
        request.MessageId.ShouldBe("msg-1");
        request.IdempotencyKey.ShouldBe("msg-1");
        request.Tenant.ShouldBe("acme");
        request.Domain.ShouldBe("agent");
        request.AggregateId.ShouldBe("hexa");
        request.CommandType.ShouldBe("DisableAgent");
        request.Extensions.ShouldNotBeNull()["actor:agentsAdmin"].ShouldBe("true");
        receipt.MessageId.ShouldBe("msg-1");
        receipt.CorrelationId.ShouldBe("corr-1");
    }

    [Fact]
    public async Task An_empty_payload_is_submitted_as_an_empty_object_rather_than_failing()
    {
        CaptureSubmit();

        await Dispatcher().DispatchAsync(Envelope(payload: []), CancellationToken.None);

        _submitted.ShouldNotBeNull().Payload.ValueKind.ShouldBe(JsonValueKind.Object);
    }

    [Fact]
    public async Task A_gateway_failure_surfaces_rather_than_being_reported_as_an_accepted_command()
    {
        _gateway
            .SubmitCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<SubmitCommandResponse>>(_ => throw Gateway(503));

        _ = await Should.ThrowAsync<EventStoreGatewayException>(
            () => Dispatcher().DispatchAsync(Envelope(), CancellationToken.None));
    }

    [Theory]
    [InlineData(400, AgentOperationErrorCode.ValidationFailed)]
    [InlineData(403, AgentOperationErrorCode.NotAuthorized)]
    [InlineData(404, AgentOperationErrorCode.Unavailable)]
    [InlineData(409, AgentOperationErrorCode.Conflict)]
    [InlineData(412, AgentOperationErrorCode.Stale)]
    [InlineData(503, AgentOperationErrorCode.Unavailable)]
    public void Gateway_failures_map_to_typed_public_codes(int statusCode, AgentOperationErrorCode expected)
        => AgentCommandDispatchFailure.Map(Gateway(statusCode)).ShouldBe(expected);

    [Fact]
    public void A_non_gateway_failure_maps_to_unavailable_rather_than_leaking_its_kind()
        => AgentCommandDispatchFailure
            .Map(new InvalidOperationException("stream agent-hexa@7 is corrupt"))
            .ShouldBe(AgentOperationErrorCode.Unavailable);

    [Theory]
    [InlineData("EXT-SECRETS-1")]
    [InlineData("EXT-HOST-1")]
    public void Unavailable_dependency_maps_to_typed_dependency_not_available_with_record_id(string recordId)
    {
        var exception = new AgentDependencyNotAvailableException(recordId);

        AgentCommandDispatchFailure.Map(exception).ShouldBe(AgentOperationErrorCode.DependencyNotAvailable);
        AgentOperationResult<string> failure = AgentCommandDispatchFailure.Fail<string>(exception, "01ARZ3NDEKTSV4RRFFQ69G5FAW");
        failure.Status.ShouldBe(AgentOperationStatus.Unavailable);
        failure.CorrelationId.ShouldBe("01ARZ3NDEKTSV4RRFFQ69G5FAW");
        failure.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.DependencyNotAvailable);
        failure.Error.Dependency.ShouldBe(new Hexalith.Agents.Contracts.Security.DependencyNotAvailable(recordId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_dependency_record_id_maps_to_unavailable_with_no_dependency_payload(string? recordId)
    {
        var exception = new AgentDependencyNotAvailableException(recordId!);

        AgentCommandDispatchFailure.Map(exception).ShouldBe(AgentOperationErrorCode.Unavailable);
        AgentOperationResult<string> failure = AgentCommandDispatchFailure.Fail<string>(exception, "01ARZ3NDEKTSV4RRFFQ69G5FAW");
        failure.Status.ShouldBe(AgentOperationStatus.Unavailable);
        failure.CorrelationId.ShouldBe("01ARZ3NDEKTSV4RRFFQ69G5FAW");
        failure.Error.ShouldNotBeNull().Code.ShouldBe(AgentOperationErrorCode.Unavailable);
        failure.Error.Dependency.ShouldBeNull();
    }

    [Theory]
    [InlineData("invalid-operation", "expiry")]
    [InlineData("invalid-operation", "rollback")]
    [InlineData("dependency-unavailable", "expiry")]
    [InlineData("dependency-unavailable", "rollback")]
    public async Task Pre_submit_admission_fault_after_authority_expiry_or_rollback_throws_authority_expired(string faultKind, string mode)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset started = clock.Now;
        var authority = new AgentAuthorityValidity(clock, started, started.AddSeconds(5));
        AgentCommandIntent baseIntent = Envelope();
        var intent = new AgentCommandIntent(baseIntent.MessageId, baseIntent.TenantId, baseIntent.Domain, baseIntent.AggregateId,
            baseIntent.CommandType, baseIntent.Payload, baseIntent.CorrelationId, baseIntent.CausationId, baseIntent.UserId, baseIntent.Extensions)
        {
            Authority = authority,
        };
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>())
            .Returns<Task<AgentCommandIntent>>(async _ =>
            {
                await Task.Yield();
                clock.Now = started.AddSeconds(2);
                authority.IsCurrent.ShouldBeTrue();
                clock.Now = mode == "rollback" ? started.AddSeconds(1) : started.AddSeconds(5);
                throw faultKind == "dependency-unavailable"
                    ? new AgentDependencyNotAvailableException("EXT-SECRETS-1")
                    : new InvalidOperationException("pre-submit-admission-fault");
            });

        _ = await Should.ThrowAsync<AgentCommandAuthorityExpiredException>(
            () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, CancellationToken.None));

        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pre_submit_admission_fault_with_current_authority_rethrows_original_fault_without_gateway_call(bool dependencyFault)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset started = clock.Now;
        var authority = new AgentAuthorityValidity(clock, started, started.AddSeconds(30));
        AgentCommandIntent baseIntent = Envelope();
        var intent = new AgentCommandIntent(baseIntent.MessageId, baseIntent.TenantId, baseIntent.Domain, baseIntent.AggregateId,
            baseIntent.CommandType, baseIntent.Payload, baseIntent.CorrelationId, baseIntent.CausationId, baseIntent.UserId, baseIntent.Extensions)
        {
            Authority = authority,
        };
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>())
            .Returns<Task<AgentCommandIntent>>(async _ =>
            {
                await Task.Yield();
                clock.Now = started.AddSeconds(2);
                throw dependencyFault
                    ? new AgentDependencyNotAvailableException("EXT-SECRETS-1")
                    : new InvalidOperationException("pre-submit-current-fault");
            });

        if (dependencyFault)
        {
            AgentDependencyNotAvailableException error = await Should.ThrowAsync<AgentDependencyNotAvailableException>(
                () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, CancellationToken.None));
            error.RecordId.ShouldBe("EXT-SECRETS-1");
        }
        else
        {
            InvalidOperationException error = await Should.ThrowAsync<InvalidOperationException>(
                () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, CancellationToken.None));
            error.Message.ShouldBe("pre-submit-current-fault");
        }

        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pre_submit_foreign_token_cancellation_enforces_authority_expiry_or_rethrows_when_current(bool expired)
    {
        using var foreign = new CancellationTokenSource();
        foreign.Cancel();
        var clock = new Story54TimeProvider();
        DateTimeOffset started = clock.Now;
        var authority = new AgentAuthorityValidity(clock, started, started.AddSeconds(5));
        AgentCommandIntent baseIntent = Envelope();
        var intent = new AgentCommandIntent(baseIntent.MessageId, baseIntent.TenantId, baseIntent.Domain, baseIntent.AggregateId,
            baseIntent.CommandType, baseIntent.Payload, baseIntent.CorrelationId, baseIntent.CausationId, baseIntent.UserId, baseIntent.Extensions)
        {
            Authority = authority,
        };
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>())
            .Returns<Task<AgentCommandIntent>>(async _ =>
            {
                await Task.Yield();
                clock.Now = expired ? started.AddSeconds(5) : started.AddSeconds(2);
                throw new OperationCanceledException("foreign-timeout", foreign.Token);
            });

        if (expired)
        {
            _ = await Should.ThrowAsync<AgentCommandAuthorityExpiredException>(
                () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, CancellationToken.None));
        }
        else
        {
            OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(
                () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, CancellationToken.None));
            error.CancellationToken.ShouldBe(foreign.Token);
        }

        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Pre_submit_admission_fault_after_cancellation_propagates_cancellation_over_authority_expiry()
    {
        using var cancellation = new CancellationTokenSource();
        var clock = new Story54TimeProvider();
        DateTimeOffset started = clock.Now;
        var authority = new AgentAuthorityValidity(clock, started, started.AddSeconds(5));
        AgentCommandIntent baseIntent = Envelope();
        var intent = new AgentCommandIntent(baseIntent.MessageId, baseIntent.TenantId, baseIntent.Domain, baseIntent.AggregateId,
            baseIntent.CommandType, baseIntent.Payload, baseIntent.CorrelationId, baseIntent.CausationId, baseIntent.UserId, baseIntent.Extensions)
        {
            Authority = authority,
        };
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>())
            .Returns<Task<AgentCommandIntent>>(async _ =>
            {
                await Task.Yield();
                clock.Now = started.AddSeconds(5);
                cancellation.Cancel();
                throw new InvalidOperationException("pre-submit-fault-after-cancel");
            });

        OperationCanceledException error = await Should.ThrowAsync<OperationCanceledException>(
            () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, cancellation.Token));

        error.CancellationToken.ShouldBe(cancellation.Token);
        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pre_submit_admission_null_or_tampered_result_after_authority_expiry_throws_authority_expired(bool returnNull)
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset started = clock.Now;
        var authority = new AgentAuthorityValidity(clock, started, started.AddSeconds(5));
        AgentCommandIntent baseIntent = Envelope();
        var intent = new AgentCommandIntent(baseIntent.MessageId, baseIntent.TenantId, baseIntent.Domain, baseIntent.AggregateId,
            baseIntent.CommandType, baseIntent.Payload, baseIntent.CorrelationId, baseIntent.CausationId, baseIntent.UserId, baseIntent.Extensions)
        {
            Authority = authority,
        };
        var admission = Substitute.For<IAgentTrustedCommandAdmission>();
        admission.AdmitAsync(intent, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                clock.Now = started.AddSeconds(5);
                return returnNull
                    ? null!
                    : new AgentCommandIntent(intent.MessageId, "other-tenant", intent.Domain, intent.AggregateId,
                        intent.CommandType, intent.Payload, intent.CorrelationId, intent.CausationId, intent.UserId, intent.Extensions)
                    {
                        Authority = intent.Authority,
                    };
            });

        _ = await Should.ThrowAsync<AgentCommandAuthorityExpiredException>(
            () => new EventStoreAgentCommandDispatcher(_gateway, admission).DispatchAsync(intent, CancellationToken.None));

        _gateway.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Post_submit_gateway_fault_after_authority_expiry_preserves_gateway_failure()
    {
        var clock = new Story54TimeProvider();
        DateTimeOffset started = clock.Now;
        var authority = new AgentAuthorityValidity(clock, started, started.AddSeconds(5));
        AgentCommandIntent baseIntent = Envelope();
        var intent = new AgentCommandIntent(baseIntent.MessageId, baseIntent.TenantId, baseIntent.Domain, baseIntent.AggregateId,
            baseIntent.CommandType, baseIntent.Payload, baseIntent.CorrelationId, baseIntent.CausationId, baseIntent.UserId, baseIntent.Extensions)
        {
            Authority = authority,
        };
        _gateway
            .SubmitCommandAsync(Arg.Any<SubmitCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<SubmitCommandResponse>>(_ =>
            {
                clock.Now = started.AddSeconds(5);
                throw Gateway(503);
            });

        _ = await Should.ThrowAsync<EventStoreGatewayException>(
            () => Dispatcher().DispatchAsync(intent, CancellationToken.None));
    }

    private EventStoreAgentCommandDispatcher Dispatcher() => new(_gateway, new FixtureTrustedCommandAdmission());

    private void CaptureSubmit()
        => _gateway
            .SubmitCommandAsync(Arg.Do<SubmitCommandRequest>(request => _submitted = request), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResponse("corr-1", null, "msg-1"));

    private static EventStoreGatewayException Gateway(int statusCode)
        => new(statusCode, "gateway failure", detail: "stream agent-hexa@revision 7");

    private static AgentCommandIntent Envelope(byte[]? payload = null)
        => new(
            "msg-1",
            "acme",
            "agent",
            "hexa",
            "DisableAgent",
            payload ?? JsonSerializer.SerializeToUtf8Bytes(new { agentId = "hexa" }),
            "corr-1",
            CausationId: null,
            "admin-user",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["actor:agentsAdmin"] = "true" });
}
