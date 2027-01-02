namespace Hexalith.Agents.Server.Tests;

using System.Diagnostics;
using System.IO;
using System.Security;

using Shouldly;

/// <summary>
/// Negative rejection tests for the shared <c>Hexalith.Builds</c> consumer-authority validator, separated from
/// <see cref="PackageVersionCentralizationTests"/> so they run in parallel with whole-repository validation.
/// </summary>
public sealed class PackageVersionAuthorityRejectionTests
{
    private const int ProcessTimeoutMilliseconds = 120_000;

    /// <summary>Verifies consumer <c>PackageVersion</c> items are rejected.</summary>
    [Fact]
    public void SharedValidatorShouldRejectConsumerPackageVersionItems()
        => AssertSharedValidatorRejects(
            "<ItemGroup><PackageVersion Include=\"Local.Package\" Version=\"1.0.0\" /></ItemGroup>",
            string.Empty,
            string.Empty,
            "Directory.Packages.props contains consumer PackageVersion Include 'Local.Package'.");

    /// <summary>Verifies authoritative catalog version property overrides are rejected.</summary>
    [Fact]
    public void SharedValidatorShouldRejectAuthoritativeVersionPropertyOverrides()
        => AssertSharedValidatorRejects(
            "<PropertyGroup><HexalithEventStoreVersion>0.0.1</HexalithEventStoreVersion></PropertyGroup>",
            string.Empty,
            string.Empty,
            "Directory.Packages.props overrides authoritative version property 'HexalithEventStoreVersion'.");

    /// <summary>Verifies inline <c>PackageReference</c> <c>Version</c> metadata is rejected.</summary>
    [Fact]
    public void SharedValidatorShouldRejectInlinePackageReferenceVersions()
        => AssertSharedValidatorRejects(
            string.Empty,
            string.Empty,
            " Version=\"0.0.1\"",
            "Consumer.csproj contains PackageReference Version metadata '0.0.1'.");

    /// <summary>Verifies <c>PackageReference</c> <c>VersionOverride</c> metadata is rejected.</summary>
    [Fact]
    public void SharedValidatorShouldRejectPackageReferenceVersionOverrides()
        => AssertSharedValidatorRejects(
            string.Empty,
            string.Empty,
            " VersionOverride=\"0.0.1\"",
            "Consumer.csproj contains PackageReference VersionOverride metadata '0.0.1'.");

    private static void AssertSharedValidatorRejects(
        string wrapperDeclaration,
        string buildDeclaration,
        string packageReferenceMetadata,
        string expectedDiagnostic)
    {
        DirectoryInfo fixture = Directory.CreateTempSubdirectory("hexalith-agents-package-authority-");
        try
        {
            string catalogPath = ModuleLayout.RootFile(
                "references/Hexalith.Builds/Props/Directory.Packages.props");
            string escapedCatalogPath = SecurityElement.Escape(catalogPath.Replace('\\', '/'))!;
            File.WriteAllText(
                Path.Combine(fixture.FullName, "Directory.Packages.props"),
                $"""
                <Project>
                  <PropertyGroup>
                    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
                  </PropertyGroup>
                  <Import Project="{escapedCatalogPath}" />
                  {wrapperDeclaration}
                </Project>
                """);
            File.WriteAllText(
                Path.Combine(fixture.FullName, "Directory.Build.props"),
                $"<Project>{buildDeclaration}</Project>");
            File.WriteAllText(
                Path.Combine(fixture.FullName, "Consumer.csproj"),
                $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net11.0</TargetFramework>
                  </PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="Shouldly"{packageReferenceMetadata} />
                  </ItemGroup>
                </Project>
                """);

            ProcessStartInfo startInfo = new()
            {
                FileName = "pwsh",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string argument in new[]
            {
                "-NoProfile",
                "-File",
                ModuleLayout.RootFile("references/Hexalith.Builds/Tools/validate-consumer-package-authority.ps1"),
                "-RepositoryRoot",
                fixture.FullName,
                "-CatalogPath",
                catalogPath,
            })
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = new() { StartInfo = startInfo };
            process.Start().ShouldBeTrue("The shared Hexalith.Builds consumer-authority validator must be executable.");
            Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
            Task<string> standardError = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(ProcessTimeoutMilliseconds))
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException(
                    $"The shared package-authority validator did not exit within {ProcessTimeoutMilliseconds / 1000} seconds.");
            }

            string output = standardOutput.GetAwaiter().GetResult() + standardError.GetAwaiter().GetResult();

            process.ExitCode.ShouldNotBe(0, "A consumer-owned package version must fail the shared authority validator.");
            output.ShouldContain(expectedDiagnostic);
            output.ShouldContain("Consumer package authority validation failed");
        }
        finally
        {
            fixture.Delete(true);
        }
    }
}
