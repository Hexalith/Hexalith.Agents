#!/usr/bin/env pwsh
[CmdletBinding()]
param(
    [ValidateSet('Local', 'Live')] [string] $Mode = 'Local',
    [string] $LiveManifest,
    [string] $AcceptedManifestSha256,
    [Parameter(Mandatory = $true)] [string] $ArtifactsPath
)

$ErrorActionPreference = 'Stop'
$arguments = @(
    (Join-Path $PSScriptRoot 'ext-provider-1/verify.py'),
    '--mode', $Mode,
    '--artifacts', $ArtifactsPath
)
if ($LiveManifest) { $arguments += @('--manifest', $LiveManifest) }
if ($AcceptedManifestSha256) { $arguments += @('--accepted-sha256', $AcceptedManifestSha256) }
& python3 @arguments
exit $LASTEXITCODE
