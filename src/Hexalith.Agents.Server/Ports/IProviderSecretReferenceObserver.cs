using System.Threading;
using System.Threading.Tasks;

namespace Hexalith.Agents.Server.Ports;

/// <summary>
/// Server-internal port (<c>EXT-SECRETS-BASE-1</c>; AD-9, AD-14) that observes whether an opaque provider
/// configuration reference currently resolves without exposing any secret value or vault URI.
/// </summary>
public interface IProviderSecretReferenceObserver
{
    /// <summary>
    /// Observes whether <paramref name="configurationReferenceId"/> currently resolves for the identified platform
    /// provider/model entry.
    /// </summary>
    /// <param name="providerId">The stable provider identifier.</param>
    /// <param name="modelId">The stable model identifier.</param>
    /// <param name="configurationReferenceId">The opaque operator-supplied configuration handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The safe observation outcome and timestamp.</returns>
    Task<ProviderSecretReferenceObservation> ObserveAsync(
        string providerId,
        string modelId,
        string configurationReferenceId,
        CancellationToken cancellationToken);
}
