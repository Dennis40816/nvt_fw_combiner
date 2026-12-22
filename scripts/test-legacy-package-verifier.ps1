# Copyright (c) 2026 MSP/FW3. All rights reserved.
#requires -Version 7.0
# Host-only: builds the unmodified pinned verifier; never installs or launches the candidate.
# Diagnostic admission check for the real v1.2.1 verifier, not proof for every 1.2.x installation.
# A 1.3.0 ZIP containing licenses/Nvt.Core/LICENSE is expected to fail this check.
# Rejection remains a non-zero failure; this command does not certify catalog authenticity
# or installed Bootstrap startup. See docs/ci/release-package.md.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$WorktreePath,
    [Parameter(Mandatory = $true)][string]$PackagePath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ExpectedCommit = '0cb57b907f1266e96a9341e4a487483e07449ce4'
$Root = (Resolve-Path -LiteralPath $WorktreePath).Path
$Candidate = (Resolve-Path -LiteralPath $PackagePath).Path
if (-not $Candidate.EndsWith('.zip', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Legacy verifier requires a candidate ZIP.'
}
$env:NFC_TEST_AREA_ROOT = [Environment]::GetEnvironmentVariable('NFC_TEST_AREA_ROOT', 'User')
if ([string]::IsNullOrWhiteSpace($env:NFC_TEST_AREA_ROOT) -or
    -not [IO.Path]::IsPathFullyQualified($env:NFC_TEST_AREA_ROOT)) {
    throw 'Declare an absolute user-level NFC_TEST_AREA_ROOT before running the host verifier.'
}
$env:TEMP = Join-Path $env:NFC_TEST_AREA_ROOT 'temp'
if (-not (Test-Path -LiteralPath $env:TEMP -PathType Container)) {
    throw 'The declared test area must already have its temp child.'
}
$env:TMP = $env:TEMP
$env:TMPDIR = $env:TEMP
$TestArea = [IO.Path]::GetFullPath($env:NFC_TEST_AREA_ROOT)
$RootPrefix = $Root.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if ([string]::Equals($TestArea, $Root, [StringComparison]::OrdinalIgnoreCase) -or
    $TestArea.StartsWith($RootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The declared test area must be outside the worktree.'
}
$ActualCommit = & git -C $Root rev-parse 'v1.2.1^{}'
if ($LASTEXITCODE -ne 0 -or $ActualCommit -cne $ExpectedCommit) {
    throw 'Local v1.2.1 tag does not resolve to the frozen verifier source.'
}
$DotNet = Join-Path $Root '.dotnet/dotnet.exe'
if (-not (Test-Path -LiteralPath $DotNet -PathType Leaf)) {
    $DotNet = (Get-Command dotnet -ErrorAction Stop).Source
}
$EvidenceRoot = Join-Path $env:NFC_TEST_AREA_ROOT "legacy-verifier-$([guid]::NewGuid().ToString('N'))"
$Snapshot = Join-Path $EvidenceRoot 'v1.2.1'
$ArchivePath = Join-Path $EvidenceRoot 'source.zip'
New-Item -ItemType Directory -Path $Snapshot -Force | Out-Null
# git archive reads objects only. It does not create a checkout, index or worktree registration.
& git -C $Root archive --format=zip "--output=$ArchivePath" $ExpectedCommit
if ($LASTEXITCODE -ne 0) { throw 'Could not materialize the frozen source archive.' }
Expand-Archive -LiteralPath $ArchivePath -DestinationPath $Snapshot
$FrozenSchema = Join-Path $Snapshot 'docs/contracts/release-manifest-v1.schema.json'
if ((Get-FileHash -LiteralPath $FrozenSchema -Algorithm SHA256).Hash.ToLowerInvariant() -cne
    '0e060a1d8e5fcd29bd828b6c9561e56f2a28115e519f614f5eb18d1b15f60020') {
    throw 'Frozen legacy schema differs from its compatibility fixture.'
}
$Locks = @{}
Get-ChildItem -LiteralPath (Join-Path $Snapshot 'src') -Filter packages.lock.json -File -Recurse |
    ForEach-Object { $Locks[$_.FullName] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
function Assert-FrozenLocks {
    foreach ($Entry in $Locks.GetEnumerator()) {
        if ((Get-FileHash -LiteralPath $Entry.Key -Algorithm SHA256).Hash -cne $Entry.Value) {
            throw 'A tagged dependency lock changed; legacy verification is invalid.'
        }
    }
}
$RunnerRelativePath = 'tests/tools/LegacyPackageVerifier'
$RunnerRoot = Join-Path $Snapshot $RunnerRelativePath
New-Item -ItemType Directory -Path $RunnerRoot -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $Root "$RunnerRelativePath/Program.cs.in") `
    -Destination (Join-Path $RunnerRoot 'Program.cs')
Copy-Item -LiteralPath (Join-Path $Root "$RunnerRelativePath/LegacyPackageVerifier.csproj.in") `
    -Destination (Join-Path $RunnerRoot 'LegacyPackageVerifier.csproj')
$VerifierProject = Join-Path $Snapshot 'src/NvtFwCombiner.VersionManagement.Infrastructure/NvtFwCombiner.VersionManagement.Infrastructure.csproj'
$RunnerProject = Join-Path $RunnerRoot 'LegacyPackageVerifier.csproj'
Push-Location $Snapshot
try {
    & $DotNet restore $VerifierProject --locked-mode -p:RuntimeIdentifiers=win-x64
    if ($LASTEXITCODE -ne 0) { throw 'Tagged verifier locked restore failed.' }
    # Only the new runner has no pre-existing lock; all tagged locks must remain byte-identical.
    & $DotNet restore $RunnerProject --use-lock-file -p:RuntimeIdentifiers=win-x64
    if ($LASTEXITCODE -ne 0) { throw 'Legacy runner restore failed.' }
    Assert-FrozenLocks
    & $DotNet build $RunnerProject --no-restore -c Release -p:RuntimeIdentifiers=win-x64 -p:TreatWarningsAsErrors=true
    if ($LASTEXITCODE -ne 0) { throw 'Legacy verifier/runner build failed.' }
    Assert-FrozenLocks
    $RunnerDll = Join-Path $RunnerRoot 'bin/Release/net10.0/NvtFwCombiner.Infrastructure.Tests.dll'
    & $DotNet exec $RunnerDll $Candidate 2>&1 |
        Tee-Object -FilePath (Join-Path $EvidenceRoot 'verification.txt')
    if ($LASTEXITCODE -ne 0) { throw 'The real v1.2.1 verifier or managed Launcher admission rejected the candidate.' }
    Write-Host "Legacy verifier evidence retained at: $EvidenceRoot"
}
finally {
    Pop-Location
}
