using System;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Agents.Contracts.ProviderCatalog;
using Hexalith.Agents.Server.Projections;
using Hexalith.EventStore.DomainService;

namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Agents-owned fail-closed <see cref="IDomainServiceAdministratorVerifier"/> for EventStore <c>/query</c>
/// platform catalog reads (DW-21; FR-20, FR-21). Validates the verified originating human against current
/// human-actor and <c>global-administrators</c> authority, throwing when current-authority sources fail or are
/// unavailable so the domain-service endpoint fails closed with HTTP 503 before reading any catalog projection.
/// </summary>
public sealed class AgentsDomainServiceAdministratorVerifier(
    ICurrentTenantAuthoritySource tenantSource,
    ICurrentHumanActorSource actorSource,
    IAgentDependencyAvailability availability,
    TimeProvider? clock = null) : IDomainServiceAdministratorVerifier
{
    private readonly ICurrentTenantAuthoritySource _tenantSource = tenantSource
        ?? throw new ArgumentNullException(nameof(tenantSource));

    private readonly ICurrentHumanActorSource _actorSource = actorSource
        ?? throw new ArgumentNullException(nameof(actorSource));

    private readonly IAgentDependencyAvailability _availability = availability
        ?? throw new ArgumentNullException(nameof(availability));

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<bool> IsCurrentGlobalAdministratorAsync(
        DomainServiceAdministratorClaim claim,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(claim.UserId)
            || !string.Equals(claim.TenantId, ProviderCatalogIdentity.PlatformTenantId, StringComparison.Ordinal)
            || !string.Equals(claim.Domain, ProviderCatalogReadModelAddresses.Domain, StringComparison.Ordinal))
        {
            return false;
        }

        if (_availability.Check("EXT-HOST-1") is not null
            || _availability.Check("EXT-PARTIES-1") is not null
            || _availability.Check("EXT-SECRETS-1") is not null
            || _actorSource is UnavailableCurrentHumanActorSource
            || _tenantSource is UnavailableCurrentTenantAuthoritySource)
        {
            throw new InvalidOperationException("Current administrator authority sources are unavailable.");
        }

        DateTimeOffset started = _clock.GetUtcNow();
        CurrentHumanActorEvidence? actor;
        TenantAuthorityEvidence? roles;
        DateTimeOffset actorCompletedAt;
        try
        {
            actor = await _actorSource
                .ReadAsync(ProviderCatalogIdentity.PlatformTenantId, claim.UserId, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            actorCompletedAt = _clock.GetUtcNow();
            if (actor is null
                || !actor.IsCurrentFor(ProviderCatalogIdentity.PlatformTenantId, claim.UserId, null, started, actorCompletedAt))
            {
                return false;
            }

            roles = await _tenantSource
                .ReadAsync(ProviderCatalogIdentity.PlatformTenantId, globalAdministrators: true, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }

        if (roles is null)
        {
            throw new InvalidOperationException("Current global-administrators authority evidence is unavailable.");
        }

        DateTimeOffset now = _clock.GetUtcNow();
        if (now < actorCompletedAt
            || !actor.IsCurrentFor(ProviderCatalogIdentity.PlatformTenantId, claim.UserId, null, started, now))
        {
            return false;
        }

        return ProjectedTenantAccessReader.Grants(
            roles,
            ProviderCatalogIdentity.PlatformTenantId,
            actor.ActorId,
            HttpAgentAdministrationContextProvider.PlatformOperatorRole,
            partyId: null,
            global: true,
            now,
            notBefore: started);
    }
}
