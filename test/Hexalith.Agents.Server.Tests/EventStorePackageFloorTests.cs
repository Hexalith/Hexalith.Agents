namespace Hexalith.Agents.Server.Tests;

using System.IO;

using Shouldly;

/// <summary>
/// Synthetic fixture tests for <c>eng/verify-eventstore-package-floor.ps1</c>, separated from
/// <see cref="BuildContractConformanceTests"/> so they share one warm <c>pwsh</c> session and run in parallel with
/// MSBuild conformance probes.
/// </summary>
public sealed class EventStorePackageFloorTests(EventStorePackageFloorFixture fixture)
    : IClassFixture<EventStorePackageFloorFixture>
{
    /// <summary>Verifies compatible stable package versions pass and prerelease/old/invalid/missing rows fail.</summary>
    /// <param name="packageVersion">Synthetic EventStore package version or null to omit EventStore rows.</param>
    /// <param name="expectedDiagnostic">Expected failure diagnostic substring, or null when passing.</param>
    /// <returns>A task representing the asynchronous assertion.</returns>
    [Theory]
    [InlineData("3.127.0", "requires Hexalith.EventStore 3.128.3 or later")]
    [InlineData("3.128.2", "requires Hexalith.EventStore 3.128.3 or later")]
    [InlineData("3.128.3-alpha", "requires Hexalith.EventStore 3.128.3 or later")]
    [InlineData("3.128.4-alpha", "requires Hexalith.EventStore 3.128.3 or later")]
    [InlineData("3.129.0-preview", "requires Hexalith.EventStore 3.128.3 or later")]
    [InlineData("not-a-version", "is not a valid SemVer 2 version")]
    [InlineData(null, "No effective package-mode Hexalith.EventStore PackageVersion rows were found")]
    [InlineData("3.128.3", null)]
    [InlineData("3.128.3+build.1", null)]
    [InlineData("3.129.0", null)]
    public async Task EventStorePackageFloorShouldRequireCompatibleStablePackageVersionRows(
        string? packageVersion,
        string? expectedDiagnostic)
    {
        DirectoryInfo tempDirectory = Directory.CreateTempSubdirectory("hexalith-agents-eventstore-floor-");
        try
        {
            string packageVersionDeclaration = packageVersion is null
                ? """<PackageVersion Include="Example.Package" Version="1.0.0" />"""
                : $"""<PackageVersion Include="Hexalith.EventStore.Client" Version="{packageVersion}" /><PackageVersion Include="Hexalith.EventStore.DomainService" Version="{packageVersion}" />""";
            string projectPath = Path.Combine(tempDirectory.FullName, "PackageFloorFixture.proj");
            File.WriteAllText(
                projectPath,
                $"""
                <Project>
                  <ItemGroup>
                    {packageVersionDeclaration}
                  </ItemGroup>
                </Project>
                """);

            (int exitCode, string output) = await fixture.RunAsync(projectPath).ConfigureAwait(true);

            if (expectedDiagnostic is null)
            {
                exitCode.ShouldBe(0, output);
                output.ShouldContain("Gate: EventStore package floor");
            }
            else
            {
                exitCode.ShouldNotBe(0);
                output.ShouldContain(expectedDiagnostic);
            }
        }
        finally
        {
            tempDirectory.Delete(true);
        }
    }

    /// <summary>Verifies both required workload-status capability package rows must be present.</summary>
    /// <param name="onlyPackage">Single EventStore package identity included in the fixture project.</param>
    /// <returns>A task representing the asynchronous assertion.</returns>
    [Theory]
    [InlineData("Hexalith.EventStore.Contracts")]
    [InlineData("Hexalith.EventStore.Client")]
    [InlineData("Hexalith.EventStore.DomainService")]
    public async Task EventStorePackageFloorRequiresBothStatusCapabilityComponents(string onlyPackage)
    {
        DirectoryInfo tempDirectory = Directory.CreateTempSubdirectory("hexalith-agents-status-components-");
        try
        {
            string projectPath = Path.Combine(tempDirectory.FullName, "PackageFloorFixture.proj");
            File.WriteAllText(
                projectPath,
                $"""<Project><ItemGroup><PackageVersion Include="{onlyPackage}" Version="3.128.3" /></ItemGroup></Project>""");

            (int exitCode, string output) = await fixture.RunAsync(projectPath).ConfigureAwait(true);

            exitCode.ShouldNotBe(0);
            output.ShouldContain("Missing required workload-status capability package row:");
        }
        finally
        {
            tempDirectory.Delete(true);
        }
    }
}
