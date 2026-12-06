using System.Security.Claims;

using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;

namespace Hexalith.Agents.Server.Ports;

/// <summary>Authenticates scope/subject, then selects one principal using current Tenants and Parties evidence.</summary>
public sealed class HttpAgentAdministrationContextProvider(IHttpContextAccessor httpContextAccessor,
    ICurrentTenantAuthoritySource? tenantSource = null, ICurrentHumanActorSource? actorSource = null,
    IAgentDependencyAvailability? availability = null, TimeProvider? clock = null) : IAgentAdministrationContextProvider
{
    /// <summary>Gets the tenant administration operation role.</summary>
    public const string AgentsAdministratorRole = "Agents.Administrator";
    /// <summary>Gets the global administration operation role.</summary>
    public const string PlatformOperatorRole = "Agents.PlatformOperator";
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <inheritdoc />
    public AgentAdministrationContext GetContext() => ReadContext(allowTransportIdentity: true);

    /// <inheritdoc />
    public AgentAdministrationContext GetQueryContext() => ReadContext(allowTransportIdentity: false);

    private AgentAdministrationContext ReadContext(bool allowTransportIdentity)
    {
        HttpContext? http = httpContextAccessor.HttpContext;
        // EventStore verifies the originating query caller separately from the authenticated transport workload.
        VerifiedQueryCaller? verifiedCaller = VerifiedQueryCaller.Get(http);
        if (!allowTransportIdentity && verifiedCaller is not null
            && verifiedCaller.OriginalQuery.CallerAuthority is not ({ Origin: "authenticated-caller" }
                or { Origin: "delegated-owner-query", OriginatingContext: not null }))
        {
            // Legacy bound-owner queries authenticate a workload-selected principal, not the originating human.
            return AgentAdministrationContext.Anonymous;
        }

        ClaimsPrincipal? principal = verifiedCaller?.Principal;
        if (principal is null)
        {
            principal = http?.User;
            if (!allowTransportIdentity && principal?.HasClaim(static claim =>
                claim.Type == EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType) == true)
            {
                return AgentAdministrationContext.Anonymous;
            }
        }

        ClaimsIdentity[] identities = principal?.Identities.Where(item => item.IsAuthenticated).ToArray() ?? [];
        if (identities.Length != 1)
        {
            return AgentAdministrationContext.Anonymous;
        }

        string[] tenants = identities[0].Claims.Where(item => item.Type is "tenantId" or "tenant_id" or "tid" or "tenant")
            .Select(item => item.Value).Distinct(StringComparer.Ordinal).ToArray();
        string[] subjects = identities[0].Claims.Where(item => item.Type is "sub" or ClaimTypes.NameIdentifier)
            .Select(item => item.Value).Distinct(StringComparer.Ordinal).ToArray();
        return tenants.Length <= 1 && subjects.Length == 1 && !string.IsNullOrWhiteSpace(subjects[0])
            ? new(tenants.SingleOrDefault() ?? string.Empty, subjects[0], false)
            : AgentAdministrationContext.Anonymous;
    }

    /// <inheritdoc />
    public async ValueTask<AgentAdministrationContext> GetContextAsync(bool platform, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        AgentAdministrationContext identity = GetContext();
        if (tenantSource is null || actorSource is null || availability is null
            || availability.Check("EXT-HOST-1") is not null || availability.Check("EXT-PARTIES-1") is not null
            || availability.Check("EXT-SECRETS-1") is not null
            || string.IsNullOrWhiteSpace(identity.ActorUserId) || string.IsNullOrWhiteSpace(identity.TenantId))
        {
            return identity;
        }

        try
        {
            DateTimeOffset started = _clock.GetUtcNow();
            CurrentHumanActorEvidence? actor = await actorSource.ReadAsync(identity.TenantId, identity.ActorUserId, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            DateTimeOffset actorCompletedAt = _clock.GetUtcNow();
            if (actor?.IsCurrentFor(identity.TenantId, identity.ActorUserId, null, started, actorCompletedAt) != true)
            {
                return identity;
            }

            TenantAuthorityEvidence? roles = null;
            try
            {
                roles = await tenantSource.ReadAsync(platform ? "system" : identity.TenantId, platform, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // A failed roles read supplies no grants. Recheck the retained actor interval below.
            }

            DateTimeOffset now = _clock.GetUtcNow();
            cancellationToken.ThrowIfCancellationRequested();
            if (now < actorCompletedAt
                || !actor.IsCurrentFor(identity.TenantId, identity.ActorUserId, null, started, now)
                || !ProjectedTenantAccessReader.Grants(roles, platform ? "system" : identity.TenantId, actor.ActorId,
                    platform ? PlatformOperatorRole : AgentsAdministratorRole, null, platform, now, started))
            {
                return identity;
            }

            return new(platform ? "system" : identity.TenantId, actor.ActorId, !platform, platform)
            {
                Authority = new(_clock, now, actor.ValidUntil < roles!.ValidUntil ? actor.ValidUntil : roles.ValidUntil),
            };
        }
        catch (Exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return identity;
        }
    }
}
