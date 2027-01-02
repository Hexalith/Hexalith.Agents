namespace Hexalith.Agents.Server.Tests;

using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Xml.Linq;

using Shouldly;

/// <summary>
/// Package-version centralization guard (AC3). Hexalith.Builds must own every package version, and the shared
/// consumer-authority validator must reject consumer declarations that attempt to become a second authority.
/// </summary>
public sealed class PackageVersionCentralizationTests
{
    private const int ProcessTimeoutMilliseconds = 120_000;
    // The whole repository validator evaluates each project and its authoritative catalog.
    private const int RepositoryValidationTimeoutMilliseconds = 600_000;
    private const int ExpectedActiveSolutionProjectCount = 12;
    private const string ArchivedExclusionPrefix = "_bmad-output/implementation-artifacts/tests/owner-delivery-2026-10-08/";
    private const string ApprovedPlatformExclusionPrefix = "_bmad-output/implementation-artifacts/tests/deferred-state-dependencies-2026-11-16/";
    private static readonly char[] _forbiddenExclusionCharacters = ['*', '?', '[', ']', '\\', ';'];

    // The only approved non-archived authority exclusions: frozen foreign Platform evidence.
    private static readonly string[] _approvedPlatformExclusions =
    [
        ApprovedPlatformExclusionPrefix + "coordinator-final-dependencies/platform/catalog/20261116T134852Z-668b8b128a6b4ff098a9ce224c0649ed/artifacts/platform-components/catalog-reader/Hexalith.Platform.CatalogBuilder.csproj",
        ApprovedPlatformExclusionPrefix + "coordinator-final-dependencies/platform/local-inputs/Hexalith.Platform/src/Hexalith.Platform.Composition/Hexalith.Platform.Composition.csproj",
        ApprovedPlatformExclusionPrefix + "platform-corrected/platform/catalog/20261116T123849Z-724c847ff7be495aacb4b30f5f9942c3/artifacts/platform-components/catalog-reader/Hexalith.Platform.CatalogBuilder.csproj",
        ApprovedPlatformExclusionPrefix + "platform-corrected/platform/local-inputs/Hexalith.Platform/src/Hexalith.Platform.Composition/Hexalith.Platform.Composition.csproj",
        ApprovedPlatformExclusionPrefix + "platform-final-correction/platform/catalog/20261116T124513Z-deb728e7995344b9a55088ff50964492/artifacts/platform-components/catalog-reader/Hexalith.Platform.CatalogBuilder.csproj",
        ApprovedPlatformExclusionPrefix + "platform-final-correction/platform/local-inputs/Hexalith.Platform/src/Hexalith.Platform.Composition/Hexalith.Platform.Composition.csproj",
    ];

    [Fact]
    public async Task WholeRepositoryShouldHaveOnePackageVersionAuthorityAsync()
    {
        string[] exclusionLines = File.ReadAllLines(ModuleLayout.RootFile("eng/package-authority-exclusions.txt"));
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] validatedExclusions = AssertOnlyApprovedAuthorityExclusions(
            exclusionLines,
            activeSolutionProjects,
            trackedProjects,
            entry => File.Exists(ModuleLayout.RootFile(entry)));

        activeSolutionProjects.Length.ShouldBe(
            ExpectedActiveSolutionProjectCount,
            "Hexalith.Agents.slnx must declare the expected active project set.");

        string exclusions = string.Join(';', validatedExclusions);
        ProcessStartInfo startInfo = new()
        {
            FileName = "pwsh",
            WorkingDirectory = ModuleLayout.ModuleRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in new[]
        {
            "-NoProfile", "-File",
            ModuleLayout.RootFile("references/Hexalith.Builds/Tools/validate-consumer-package-authority.ps1"),
            "-RepositoryRoot", ModuleLayout.ModuleRoot,
            "-CatalogPath", ModuleLayout.RootFile("references/Hexalith.Builds/Props/Directory.Packages.props"),
            "-ExcludedPath", exclusions,
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = startInfo };
        process.Start().ShouldBeTrue();
        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(RepositoryValidationTimeoutMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Whole-repository package authority validation timed out.");
        }

        string output = await standardOutput + await standardError;
        process.ExitCode.ShouldBe(0, output);
        output.ShouldContain(
            $"Consumer package authority validation passed for {activeSolutionProjects.Length} projects in ");
        output.ShouldContain($"Excluded standalone probe files: {validatedExclusions.Length}.");
    }

    [Fact]
    public void AuthorityExclusionsShouldLeaveOnlyActiveSolutionProjectsForValidation()
    {
        string[] exclusionLines = File.ReadAllLines(ModuleLayout.RootFile("eng/package-authority-exclusions.txt"));
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] moduleProjects = ModuleLayout.ProjectFiles
            .Select(path => Path.GetRelativePath(ModuleLayout.ModuleRoot, path).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        activeSolutionProjects.Length.ShouldBe(ExpectedActiveSolutionProjectCount);
        activeSolutionProjects.ShouldBe(moduleProjects);

        string[] validatedExclusions = AssertOnlyApprovedAuthorityExclusions(
            exclusionLines,
            activeSolutionProjects,
            trackedProjects,
            entry => File.Exists(ModuleLayout.RootFile(entry)));

        validatedExclusions
            .Count(entry => entry.StartsWith(ArchivedExclusionPrefix, StringComparison.Ordinal))
            .ShouldBe(94, "All 94 historical archived owner-delivery-2026-10-08 .csproj files must remain tracked and explicitly excluded.");
    }

    [Fact]
    public void AuthorityExclusionGuardShouldRejectActiveSolutionProject()
    {
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] validBaselineExclusions = trackedProjects.Except(activeSolutionProjects, StringComparer.Ordinal).ToArray();
        string[] mutated = [.. validBaselineExclusions, activeSolutionProjects[0]];

        ShouldAssertException exception = Should.Throw<ShouldAssertException>(() =>
            AssertOnlyApprovedAuthorityExclusions(
                mutated,
                activeSolutionProjects,
                trackedProjects,
                entry => File.Exists(ModuleLayout.RootFile(entry))));

        exception.Message.ShouldContain("active solution project");
    }

    [Theory]
    [InlineData(ArchivedExclusionPrefix + "*.csproj")]
    [InlineData(ArchivedExclusionPrefix + "review-corrections/focused-sdk-harnes?.csproj")]
    [InlineData(ArchivedExclusionPrefix + "review-corrections/focused-sdk-harnes[s].csproj")]
    [InlineData(ArchivedExclusionPrefix + "../../../../src/Hexalith.Agents/Hexalith.Agents.csproj")]
    [InlineData(ArchivedExclusionPrefix + "./review-corrections/focused-sdk-harness.csproj")]
    [InlineData(ArchivedExclusionPrefix + "/review-corrections/focused-sdk-harness.csproj")]
    [InlineData("/" + ArchivedExclusionPrefix + "review-corrections/focused-sdk-harness.csproj")]
    [InlineData("_bmad-output\\implementation-artifacts\\tests\\owner-delivery-2026-10-08\\review-corrections\\focused-sdk-harness.csproj")]
    [InlineData(ArchivedExclusionPrefix + "review-corrections/focused-sdk-harness.csproj;src/Hexalith.Agents/Hexalith.Agents.csproj")]
    public void AuthorityExclusionGuardShouldRejectWildcardsAndUnsafePathSegments(string invalidEntry)
    {
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] validBaselineExclusions = trackedProjects.Except(activeSolutionProjects, StringComparer.Ordinal).ToArray();
        string[] mutated = [.. validBaselineExclusions, invalidEntry];

        Should.Throw<ShouldAssertException>(() =>
            AssertOnlyApprovedAuthorityExclusions(
                mutated,
                activeSolutionProjects,
                [.. trackedProjects, invalidEntry],
                _ => true));
    }

    [Fact]
    public void AuthorityExclusionGuardShouldRejectMissingFile()
    {
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] validBaselineExclusions = trackedProjects.Except(activeSolutionProjects, StringComparer.Ordinal).ToArray();
        const string missingEntry = ArchivedExclusionPrefix + "nonexistent/Missing.csproj";

        ShouldAssertException exception = Should.Throw<ShouldAssertException>(() =>
            AssertOnlyApprovedAuthorityExclusions(
                [.. validBaselineExclusions, missingEntry],
                activeSolutionProjects,
                [.. trackedProjects, missingEntry],
                entry => File.Exists(ModuleLayout.RootFile(entry))));

        exception.Message.ShouldContain("existing project file");
    }

    [Theory]
    [InlineData("_bmad-output/implementation-artifacts/tests/unapproved-archive/Extra.csproj")]
    [InlineData(ApprovedPlatformExclusionPrefix + "unapproved-snapshot/Extra.csproj")]
    [InlineData("tools/Unauthorized.csproj")]
    public void AuthorityExclusionGuardShouldRejectPathsOutsideApprovedPrefixes(string unapprovedEntry)
    {
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] validBaselineExclusions = trackedProjects.Except(activeSolutionProjects, StringComparer.Ordinal).ToArray();

        ShouldAssertException exception = Should.Throw<ShouldAssertException>(() =>
            AssertOnlyApprovedAuthorityExclusions(
                [.. validBaselineExclusions, unapprovedEntry],
                activeSolutionProjects,
                [.. trackedProjects, unapprovedEntry],
                _ => true));

        exception.Message.ShouldContain("neither archived evidence nor an approved Platform snapshot");
    }

    [Fact]
    public void AuthorityExclusionGuardShouldRejectMissingApprovedPlatformSnapshotAndUnexcludedArchiveProject()
    {
        string[] activeSolutionProjects = LoadActiveSolutionProjects();
        string[] trackedProjects = LoadTrackedProjects();
        string[] validBaselineExclusions = trackedProjects.Except(activeSolutionProjects, StringComparer.Ordinal).ToArray();

        string omittedPlatform = _approvedPlatformExclusions[0];
        Should.Throw<ShouldAssertException>(() =>
            AssertOnlyApprovedAuthorityExclusions(
                validBaselineExclusions.Where(entry => !string.Equals(entry, omittedPlatform, StringComparison.Ordinal)).ToArray(),
                activeSolutionProjects,
                trackedProjects.Where(entry => !string.Equals(entry, omittedPlatform, StringComparison.Ordinal)).ToArray(),
                entry => File.Exists(ModuleLayout.RootFile(entry))));

        string omittedArchive = validBaselineExclusions.First(entry => entry.StartsWith(ArchivedExclusionPrefix, StringComparison.Ordinal));
        ShouldAssertException unexcludedException = Should.Throw<ShouldAssertException>(() =>
            AssertOnlyApprovedAuthorityExclusions(
                validBaselineExclusions.Where(entry => !string.Equals(entry, omittedArchive, StringComparison.Ordinal)).ToArray(),
                activeSolutionProjects,
                trackedProjects,
                entry => File.Exists(ModuleLayout.RootFile(entry))));

        unexcludedException.Message.ShouldContain("all and only the active projects declared in Hexalith.Agents.slnx");
    }

    [Fact]
    public void NoProjectShouldDeclareInlinePackageReferenceVersions()
    {
        string[] projectFiles = ModuleLayout.ProjectFiles;

        projectFiles.ShouldNotBeEmpty("Expected to discover the module's .csproj files for the centralization guard.");

        foreach (string projectFile in projectFiles)
        {
            XDocument document = XDocument.Load(projectFile);

            bool hasInlineVersion = document
                .Descendants()
                .Where(element => string.Equals(element.Name.LocalName, "PackageReference", StringComparison.OrdinalIgnoreCase))
                .Any(HasInlineVersion);

            hasInlineVersion.ShouldBeFalse(
                $"'{Path.GetFileName(projectFile)}' declares inline PackageReference Version or VersionOverride metadata. "
                + "Hexalith.Builds must own all package versions.");
        }
    }

    [Fact]
    public void SharedValidatorShouldRejectConsumerPackageVersionItems()
        => AssertSharedValidatorRejects(
            "<ItemGroup><PackageVersion Include=\"Local.Package\" Version=\"1.0.0\" /></ItemGroup>",
            string.Empty,
            string.Empty,
            "Directory.Packages.props contains consumer PackageVersion Include 'Local.Package'.");

    [Fact]
    public void SharedValidatorShouldRejectAuthoritativeVersionPropertyOverrides()
        => AssertSharedValidatorRejects(
            "<PropertyGroup><HexalithEventStoreVersion>0.0.1</HexalithEventStoreVersion></PropertyGroup>",
            string.Empty,
            string.Empty,
            "Directory.Packages.props overrides authoritative version property 'HexalithEventStoreVersion'.");

    [Fact]
    public void SharedValidatorShouldRejectInlinePackageReferenceVersions()
        => AssertSharedValidatorRejects(
            string.Empty,
            string.Empty,
            " Version=\"0.0.1\"",
            "Consumer.csproj contains PackageReference Version metadata '0.0.1'.");

    [Fact]
    public void SharedValidatorShouldRejectPackageReferenceVersionOverrides()
        => AssertSharedValidatorRejects(
            string.Empty,
            string.Empty,
            " VersionOverride=\"0.0.1\"",
            "Consumer.csproj contains PackageReference VersionOverride metadata '0.0.1'.");

    private static string[] LoadActiveSolutionProjects()
    {
        XDocument solution = XDocument.Load(ModuleLayout.RootFile("Hexalith.Agents.slnx"));
        string[] projects = solution
            .Descendants()
            .Where(element => string.Equals(element.Name.LocalName, "Project", StringComparison.Ordinal))
            .Select(element => element.Attribute("Path")?.Value)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!.Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        projects.Distinct(StringComparer.Ordinal).Count().ShouldBe(
            projects.Length,
            "Hexalith.Agents.slnx must not declare duplicate project paths.");
        return projects;
    }

    private static string[] LoadTrackedProjects()
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = "git",
            WorkingDirectory = ModuleLayout.ModuleRoot,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in new[] { "-C", ModuleLayout.ModuleRoot, "ls-files", "-z", "--", "*.csproj" })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new() { StartInfo = startInfo };
        process.Start().ShouldBeTrue("git ls-files must be executable to enumerate tracked projects.");
        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(ProcessTimeoutMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("git ls-files timed out while enumerating tracked .csproj files.");
        }

        string stdout = standardOutput.GetAwaiter().GetResult();
        string stderr = standardError.GetAwaiter().GetResult();
        process.ExitCode.ShouldBe(0, $"git ls-files failed while enumerating tracked .csproj files: {stderr}");

        return stdout
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(path => path.Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
    }

    private static string[] AssertOnlyApprovedAuthorityExclusions(
        string[] lines,
        IReadOnlyCollection<string> activeSolutionProjects,
        IReadOnlyCollection<string> trackedProjects,
        Func<string, bool> fileExists)
    {
        string[] entries = lines
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToArray();

        entries.ShouldNotBeEmpty("The package authority exclusion list must not be empty.");
        entries.Distinct(StringComparer.Ordinal).Count().ShouldBe(entries.Length, "Package authority exclusions must be unique.");

        HashSet<string> activeSolutionSet = new(activeSolutionProjects, StringComparer.Ordinal);
        HashSet<string> trackedSet = new(trackedProjects, StringComparer.Ordinal);

        foreach (string entry in entries)
        {
            (Path.IsPathRooted(entry) || entry.StartsWith('/'))
                .ShouldBeFalse($"Package authority exclusion '{entry}' must be a repository-relative path.");
            (entry.IndexOfAny(_forbiddenExclusionCharacters) >= 0)
                .ShouldBeFalse($"Package authority exclusion '{entry}' must not contain wildcards, backslashes, or semicolons.");
            entry.Split('/').Any(segment => segment.Length == 0 || segment is "." or "..")
                .ShouldBeFalse($"Package authority exclusion '{entry}' must not contain empty, '.', or '..' path segments.");
            entry.EndsWith(".csproj", StringComparison.Ordinal)
                .ShouldBeTrue($"Package authority exclusion '{entry}' must name a .csproj file.");
            activeSolutionSet.Contains(entry)
                .ShouldBeFalse($"Package authority exclusion '{entry}' must not target an active solution project.");
            (entry.StartsWith(ArchivedExclusionPrefix, StringComparison.Ordinal)
                || _approvedPlatformExclusions.Contains(entry, StringComparer.Ordinal))
                .ShouldBeTrue($"Package authority exclusion '{entry}' is neither archived evidence nor an approved Platform snapshot.");
            fileExists(entry)
                .ShouldBeTrue($"Package authority exclusion '{entry}' must name an existing project file.");
            trackedSet.Contains(entry)
                .ShouldBeTrue($"Package authority exclusion '{entry}' must name a Git-tracked .csproj file.");
        }

        entries
            .Where(entry => !entry.StartsWith(ArchivedExclusionPrefix, StringComparison.Ordinal))
            .ShouldBe(
                _approvedPlatformExclusions,
                ignoreOrder: true,
                "Only archived evidence and the six approved Platform snapshots may be excluded from package authority validation.");

        activeSolutionSet.IsSubsetOf(trackedSet)
            .ShouldBeTrue("Every active project declared in Hexalith.Agents.slnx must be tracked in Git.");

        HashSet<string> excludedSet = new(entries, StringComparer.Ordinal);
        string[] remainingProjects = trackedProjects
            .Where(project => !excludedSet.Contains(project))
            .OrderBy(project => project, StringComparer.Ordinal)
            .ToArray();
        string[] expectedActiveProjects = activeSolutionProjects
            .OrderBy(project => project, StringComparer.Ordinal)
            .ToArray();

        remainingProjects.ShouldBe(
            expectedActiveProjects,
            "Whole-repository package authority validation must evaluate all and only the active projects declared in Hexalith.Agents.slnx.");

        return entries;
    }

    private static bool HasInlineVersion(XElement packageReference)
        => packageReference.Attributes().Any(attribute =>
            string.Equals(attribute.Name.LocalName, "Version", StringComparison.OrdinalIgnoreCase)
            || string.Equals(attribute.Name.LocalName, "VersionOverride", StringComparison.OrdinalIgnoreCase))
            || packageReference.Elements().Any(child =>
                string.Equals(child.Name.LocalName, "Version", StringComparison.OrdinalIgnoreCase)
                || string.Equals(child.Name.LocalName, "VersionOverride", StringComparison.OrdinalIgnoreCase));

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
