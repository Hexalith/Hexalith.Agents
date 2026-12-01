using System;

using Hexalith.Agents.Contracts.Operations;
using Hexalith.Agents.Contracts.Security;

using Hexalith.EventStore.Client.Gateway;

namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Translates an EventStore gateway failure into a safe public operation code (Story 5.2 AC1, AC3, AC4). Only the
/// coarse category crosses the boundary: no status text, ProblemDetails detail, stream name, revision, tenant echo,
/// or stack trace ever reaches a caller.
/// </summary>
public static class AgentCommandDispatchFailure
{
    /// <summary>Maps a dispatch exception to the safe public error code a caller may see.</summary>
    /// <param name="exception">The exception raised while dispatching.</param>
    /// <returns>The safe public error code.</returns>
    public static AgentOperationErrorCode Map(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is AgentCommandAuthorityExpiredException)
        {
            return AgentOperationErrorCode.NotAuthorized;
        }

        if (exception is AgentDependencyNotAvailableException dependency
            && !string.IsNullOrWhiteSpace(dependency.RecordId))
        {
            return AgentOperationErrorCode.DependencyNotAvailable;
        }

        return exception is EventStoreGatewayException gateway
            ? gateway.StatusCode switch
            {
                400 or 422 => AgentOperationErrorCode.ValidationFailed,
                401 or 403 => AgentOperationErrorCode.NotAuthorized,
                404 => AgentOperationErrorCode.Unavailable,
                409 => AgentOperationErrorCode.Conflict,
                412 or 428 => AgentOperationErrorCode.Stale,
                _ => AgentOperationErrorCode.Unavailable,
            }
            : AgentOperationErrorCode.Unavailable;
    }

    /// <summary>Builds a safe typed failure preserving any unavailable dependency record without leaking exception text.</summary>
    /// <typeparam name="T">The operation payload type.</typeparam>
    /// <param name="exception">The exception raised while dispatching or reading.</param>
    /// <param name="correlationId">Optional sanitized correlation id.</param>
    /// <returns>The safe failed operation result.</returns>
    internal static AgentOperationResult<T> Fail<T>(Exception exception, string? correlationId = null)
    {
        AgentOperationErrorCode code = Map(exception);
        if (exception is AgentDependencyNotAvailableException dependency
            && !string.IsNullOrWhiteSpace(dependency.RecordId))
        {
            AgentOperationError error = AgentOperationError.FromCode(code) with
            {
                Dependency = new DependencyNotAvailable(dependency.RecordId),
            };
            return new AgentOperationResult<T>(AgentOperationStatus.Unavailable, default, error, null, correlationId);
        }

        return AgentOperationResult<T>.Failed(code, correlationId);
    }
}
