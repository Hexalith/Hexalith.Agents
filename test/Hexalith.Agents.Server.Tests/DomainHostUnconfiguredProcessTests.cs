namespace Hexalith.Agents.Server.Tests;

/// <summary>
/// Process smoke test for the unconfigured domain-service host, separated from <see cref="DomainHostProcessTests"/>
/// so the configured and unconfigured host processes execute in parallel.
/// </summary>
public sealed class DomainHostUnconfiguredProcessTests
{
    /// <summary>Verifies an unconfigured domain-service executable rejects both anonymous and bearer callers.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public Task UnconfiguredExecutableServesProtectedOperations()
        => DomainHostProcessTests.VerifyExecutableServesProtectedOperationsAsync(configured: false);
}
