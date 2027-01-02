namespace Hexalith.Agents.Server.Tests;

using System.IO;
using System.Xml.Linq;

using Shouldly;

/// <summary>Fails closed when any repository-owned path reacquires platform hosting.</summary>
public sealed class ForbiddenHostingOwnershipTests
{
    private static readonly string[] _guardFiles =
    [
        "scripts/nuget_package_validation.py",
        "test/Hexalith.Agents.Server.Tests/AppHostSecurityTopologyTests.cs",
        "test/Hexalith.Agents.Server.Tests/ForbiddenHostingOwnershipTests.cs",
    ];

    private static readonly string[] _hostingProjectSuffixes = [".AppHost", ".Aspire", ".ServiceDefaults"];

    // Hexalith.CiCd owns these delivered files; module tests do not assert their text.
    private static readonly string[] _cicdOwnedFiles = [".github/hexalith-ci.json", ".github/dependabot.yml"];

    [Fact]
    public void RepositoryOwnedPathsShouldContainNoHostingProjectOrConfiguration()
    {
        string[] offenders = GovernedFiles("*")
            .Where(path =>
            {
                string fileName = Path.GetFileName(path);
                string projectName = Path.GetFileNameWithoutExtension(path);
                return fileName.Equals("aspire.config.json", StringComparison.OrdinalIgnoreCase)
                    || Path.GetExtension(path).Equals(".csproj", StringComparison.OrdinalIgnoreCase)
                    && _hostingProjectSuffixes.Any(suffix => projectName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
            })
            .Concat(GovernedDirectories()
                .Where(path => _hostingProjectSuffixes.Any(suffix =>
                    Path.GetFileName(path).EndsWith(suffix, StringComparison.OrdinalIgnoreCase))))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        offenders.ShouldBeEmpty($"Hosting belongs to the platform. Forbidden owned paths: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void RepositoryOwnedTextShouldContainNoHostingSdkReferenceMarkerOrTopologyApi()
    {
        string[] forbiddenTokens =
        [
            "Aspire.AppHost.Sdk",
            "IsAspireSharedProject",
            "DistributedApplication.CreateBuilder",
            "IDistributedApplicationBuilder",
            "Aspire.Hosting",
            "AddHexalithEventStoreSecurity(",
            "AddProject<",
        ];
        string[] offenders = GovernedFiles("*")
            .Where(IsOwnedTextFile)
            .Where(path =>
            {
                string content = File.ReadAllText(path);
                return forbiddenTokens.Any(token =>
                    content.Contains(token, StringComparison.OrdinalIgnoreCase));
            })
            .ToArray();

        offenders.ShouldBeEmpty(
            $"Repository-owned hosting SDK/reference/topology APIs are forbidden: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void SolutionShouldContainEveryOwnedProjectButNoHostingOrLegacySolution()
    {
        string solution = File.ReadAllText(ModuleLayout.RootFile("Hexalith.Agents.slnx"));
        foreach (string suffix in _hostingProjectSuffixes)
        {
            solution.ShouldNotContain(suffix);
        }

        GovernedFiles("*.sln").ShouldBeEmpty();
        foreach (string projectFile in ModuleLayout.ProjectFiles)
        {
            string relative = Path.GetRelativePath(ModuleLayout.ModuleRoot, projectFile).Replace('\\', '/');
            solution.ShouldContain(relative);
        }
    }

    [Fact]
    public void OwnedProjectsShouldContainNoHostingReferenceEvenWhenNestedOrDifferentlyNamed()
    {
        foreach (string projectFile in ModuleLayout.ProjectFiles)
        {
            XDocument project = XDocument.Load(projectFile);
            string sdk = project.Root?.Attribute("Sdk")?.Value ?? string.Empty;
            sdk.ShouldNotContain("Aspire.AppHost.Sdk");

            foreach (XElement element in project.Descendants())
            {
                string include = element.Attribute("Include")?.Value ?? string.Empty;
                if (element.Name.LocalName is "ProjectReference" or "PackageReference")
                {
                    _hostingProjectSuffixes.Any(suffix => include.Contains(suffix, StringComparison.OrdinalIgnoreCase))
                        .ShouldBeFalse($"Forbidden hosting reference '{include}' in '{projectFile}'.");
                    include.Contains("Aspire.Hosting", StringComparison.OrdinalIgnoreCase)
                        .ShouldBeFalse($"Forbidden Aspire hosting package '{include}' in '{projectFile}'.");
                }

                element.Name.LocalName.Equals("IsAspireSharedProject", StringComparison.OrdinalIgnoreCase)
                    .ShouldBeFalse($"Forbidden IsAspireSharedProject marker in '{projectFile}'.");
            }
        }
    }

    private static IEnumerable<string> GovernedDirectories()
    {
        Stack<string> pending = new();
        pending.Push(ModuleLayout.ModuleRoot);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            foreach (string directory in Directory.EnumerateDirectories(current, "*", SearchOption.TopDirectoryOnly))
            {
                if (IsGovernedPath(directory))
                {
                    yield return directory;
                }

                if (!ShouldSkipDirectory(directory))
                {
                    pending.Push(directory);
                }
            }
        }
    }

    private static IEnumerable<string> GovernedFiles(string pattern)
    {
        Stack<string> pending = new();
        pending.Push(ModuleLayout.ModuleRoot);
        while (pending.Count > 0)
        {
            string current = pending.Pop();
            foreach (string file in Directory.EnumerateFiles(current, pattern, SearchOption.TopDirectoryOnly))
            {
                string relative = Path.GetRelativePath(ModuleLayout.ModuleRoot, file).Replace('\\', '/');
                if (IsGovernedRelativePath(relative)
                    && !_guardFiles.Contains(relative, StringComparer.OrdinalIgnoreCase))
                {
                    yield return file;
                }
            }

            foreach (string directory in Directory.EnumerateDirectories(current, "*", SearchOption.TopDirectoryOnly))
            {
                if (!ShouldSkipDirectory(directory))
                {
                    pending.Push(directory);
                }
            }
        }
    }

    private static bool ShouldSkipDirectory(string directoryPath)
    {
        string relative = Path.GetRelativePath(ModuleLayout.ModuleRoot, directoryPath).Replace('\\', '/');
        if (relative.Equals("references", StringComparison.OrdinalIgnoreCase)
            || relative.Equals(".git", StringComparison.OrdinalIgnoreCase)
            || relative.Equals("artifacts", StringComparison.OrdinalIgnoreCase)
            || relative.Equals(".github/workflows", StringComparison.Ordinal)
            || relative.StartsWith("_bmad", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (relative.Contains('/'))
        {
            string name = Path.GetFileName(directoryPath);
            if (name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || name.Equals("obj", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsGovernedPath(string path)
        => IsGovernedRelativePath(Path.GetRelativePath(ModuleLayout.ModuleRoot, path).Replace('\\', '/'));

    private static bool IsGovernedRelativePath(string relative)
        => !relative.StartsWith("references/", StringComparison.OrdinalIgnoreCase)
            && !relative.StartsWith(".github/workflows/", StringComparison.Ordinal)
            && !_cicdOwnedFiles.Contains(relative, StringComparer.Ordinal)
            && !relative.StartsWith("_bmad", StringComparison.OrdinalIgnoreCase)
            && !relative.StartsWith(".git/", StringComparison.OrdinalIgnoreCase)
            && !relative.StartsWith("artifacts/", StringComparison.OrdinalIgnoreCase)
            && !relative.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            && !relative.Contains("/obj/", StringComparison.OrdinalIgnoreCase);

    private static bool IsOwnedTextFile(string path)
        => Path.GetExtension(path).ToLowerInvariant() is ".cs" or ".csproj" or ".config" or ".json" or ".props"
            or ".ps1" or ".py" or ".sh" or ".slnx" or ".targets" or ".xml" or ".yaml" or ".yml";

}
