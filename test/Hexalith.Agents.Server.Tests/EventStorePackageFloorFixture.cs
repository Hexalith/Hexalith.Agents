namespace Hexalith.Agents.Server.Tests;

using System.Diagnostics;
using System.Globalization;
using System.Text;

using Shouldly;

/// <summary>
/// Keeps a single warm <c>pwsh</c> process that dot-sources <c>eng/verify-eventstore-package-floor.ps1</c> once
/// so synthetic package-floor fixture tests avoid repeated PowerShell cold startup while still executing the real
/// script and <c>dotnet msbuild</c> evaluation on every case.
/// </summary>
public sealed class EventStorePackageFloorFixture : IAsyncLifetime
{
    private const int InvocationTimeoutMilliseconds = 120_000;
    private const string SentinelPrefix = "__HEXALITH_EVENTSTORE_FLOOR_DONE__:";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private Process? _process;
    private Task<string>? _standardErrorTask;

    /// <inheritdoc />
    public ValueTask InitializeAsync()
    {
        string scriptPath = ModuleLayout.RootFile("eng/verify-eventstore-package-floor.ps1")
            .Replace("'", "''", StringComparison.Ordinal);
        string command = string.Join(
            '\n',
            "$ErrorActionPreference = 'Stop'",
            $". '{scriptPath}'",
            "while ($null -ne ($line = [Console]::In.ReadLine())) {",
            "    Push-Location $root",
            "    try {",
            "        try {",
            "            Assert-EventStorePackageFloor -PackageFloorProjectPath $line",
            "            $code = 0",
            "        }",
            "        catch {",
            "            Write-Host $_.Exception.Message",
            "            $code = 1",
            "        }",
            "    }",
            "    finally {",
            "        Pop-Location",
            "    }",
            $"    Write-Host \"{SentinelPrefix}$code\"",
            "}");

        ProcessStartInfo startInfo = new()
        {
            FileName = "pwsh",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // Match BuildContractConformanceTests: strip outer producer-build environment variables so each fixture
        // evaluates cleanly in package mode.
        foreach (string variable in new[]
        {
            "CustomBeforeDirectoryBuildProps",
            "CustomAfterMicrosoftCommonProps",
            "CustomBeforeDirectoryBuildTargets",
            "CustomAfterDirectoryBuildTargets",
            "AfterMicrosoftNETSdkTargets",
            "HEXALITH_SOURCE_MAPPING_HASH",
            "Configuration",
        })
        {
            startInfo.Environment.Remove(variable);
        }

        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NoLogo");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(command);

        Process process = new() { StartInfo = startInfo };
        process.Start().ShouldBeTrue("PowerShell (pwsh) must be available to verify the EventStore package floor.");
        _process = process;
        _standardErrorTask = process.StandardError.ReadToEndAsync();
        return ValueTask.CompletedTask;
    }

    /// <summary>Executes <c>Assert-EventStorePackageFloor</c> against a synthetic project file.</summary>
    /// <param name="projectPath">Absolute path to the fixture MSBuild project.</param>
    /// <returns>The script exit code (0 on pass, 1 on thrown error) and captured output.</returns>
    internal async Task<(int ExitCode, string Output)> RunAsync(string projectPath)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            Process process = _process ?? throw new InvalidOperationException("Fixture not initialized.");
            await process.StandardInput.WriteLineAsync(projectPath).ConfigureAwait(false);
            await process.StandardInput.FlushAsync().ConfigureAwait(false);

            StringBuilder output = new();
            using CancellationTokenSource timeout = new(InvocationTimeoutMilliseconds);
            while (true)
            {
                string? line = await process.StandardOutput
                    .ReadLineAsync(timeout.Token)
                    .ConfigureAwait(false);
                if (line is null)
                {
                    string stderr = _standardErrorTask is not null
                        ? await _standardErrorTask.ConfigureAwait(false)
                        : string.Empty;
                    throw new InvalidOperationException(
                        $"Warm pwsh floor verifier exited unexpectedly.\nStdout:\n{output}\nStderr:\n{stderr}");
                }

                if (line.StartsWith(SentinelPrefix, StringComparison.Ordinal))
                {
                    int exitCode = int.Parse(
                        line.AsSpan(SentinelPrefix.Length),
                        CultureInfo.InvariantCulture);
                    return (exitCode, output.ToString());
                }

                output.AppendLine(line);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_process is not null)
        {
            try
            {
                _process.StandardInput.Close();
                using CancellationTokenSource shutdown = new(TimeSpan.FromSeconds(5));
                await _process.WaitForExitAsync(shutdown.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Process already exited.
            }
            finally
            {
                if (_standardErrorTask is not null)
                {
                    try
                    {
                        _ = await _standardErrorTask.ConfigureAwait(false);
                    }
                    catch
                    {
                        // Ignore shutdown drain exceptions.
                    }
                }

                _process.Dispose();
                _process = null;
            }
        }

        _gate.Dispose();
    }
}
