[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$PackagePath,

    [ValidateRange(1, 30)]
    [int]$StartupWaitSeconds = 15,

    [switch]$SkipUiLaunch,

    [switch]$KeepExtracted
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$MaximumPackageBytes = 134217728
# Temporary ceiling, owner decision 2026-12-09 14:22; restore value 80000000.
# Must equal $MaximumApplicationBytes in package.ps1 and may only decrease.
$MaximumApplicationBytes = 100000000
$ApprovedExternalToolPackagePaths = @(
    'external-tools/README.md',
    'external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe',
    'external-tools/legacy-combiner/README.md',
    'external-tools/legacy-combiner/1.14.0/Combiner.exe',
    'external-tools/legacy-combiner/1.14.0/manifest.json',
    'external-tools/legacy-combiner/1.14.0/vcruntime140.dll'
) | Sort-Object

$RuntimeCatalogRoot = 'profiles/built-in/ctrlram-postbuild-v2/'
$FlashMapPath = $RuntimeCatalogRoot + 'flash-map.json'
$PackageTrustIndexPackagePath = 'profiles/built-in/package-trust-index.json'
$ApprovedPackageTrustIndexSha256 = 'eb0bd1df5517cdac8b84fe4a00bdba56123dab4f5ec82128d36f4cda9a9e5873'
$ApprovedCanonicalCapabilityPolicyPackageContract = [pscustomobject]@{
    path = 'docs/contracts/canonical-capability-policy-v1.json'
    role = 'capabilityPolicy'
    sha256 = '2aec5c453594cd18c52cea6d8e2401252dcfc32c387c35e81cb43bdf7ee982f8'
}
$ApprovedCanonicalGoldenAllowlistPath = Join-Path $PSScriptRoot '../testdata/golden/release-canonical-v1.json'
$ApprovedCanonicalGoldenAllowlistSha256 = 'dd02900f816d447e100879dcfa824d9ea6422b96eaea64bf08b7fc05dfdc8b1b'
# Packages published up to 1.2.1 ship the earlier allowlist that still carries the private provenance in the package.
$LegacyCanonicalGoldenAllowlistSha256 = '4496e7a6379e05877f0f372e5ec056938f6b279b2508400f96b52bb213219a87'
$ApprovedPublicReferenceManifestPath = Join-Path $PSScriptRoot '../docs/references/confidential-references.json'
# SHA-256 of the public confidential-reference manifest that each published package shipped, by product version.
# The release step adds the entry for a version when it is published. A version without an entry is a candidate:
# it must carry the manifest of this checkout.
$PublishedPublicReferenceManifestSha256 = @{}
$CanonicalGoldenPackagePrefix = 'reference/golden'
$CanonicalGoldenAllowlistPackagePath = 'reference/golden/release-canonical-v1.json'
$RetiredSupportPublicationPolicyPackagePaths = @(
    'docs/contracts/support-publication-policy-v1.0.0.json',
    'docs/contracts/support-publication-policy-v1.json'
)
function Get-LowerSha256 {
    param([Parameter(Mandatory = $true)][string]$Path)

    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Assert-PrebuiltCatalogManifestEntry {
    param([object[]]$Entries = @())

    $PackEntries = @($Entries | Where-Object {
        ([string]$_.path).EndsWith('.pack', [StringComparison]::OrdinalIgnoreCase)
    })
    if ($PackEntries.Count -ne 1 -or
        [string]$PackEntries[0].path -cne 'profiles/built-in/prebuilt-profile-catalog.pack' -or
        [string]$PackEntries[0].role -cne 'builtInProfile' -or
        [long]$PackEntries[0].size -lt 13 -or
        [long]$PackEntries[0].size -gt 4194304) {
        throw 'Prebuilt catalog must have exactly one bounded builtInProfile manifest entry.'
    }
}

function Assert-PackagedPrebuiltCatalog {
    param(
        [Parameter(Mandatory = $true)][string]$PackageRoot,
        [Parameter(Mandatory = $true)][string]$ApprovedTrustIndexSha256
    )

    # The shipped probe validates the canonical container; this gate compares its carried bytes to package JSON.
    $BuiltInRoot = Join-Path $PackageRoot 'profiles/built-in'
    $PackPath = Join-Path $BuiltInRoot 'prebuilt-profile-catalog.pack'
    if (-not (Test-Path -LiteralPath $PackPath -PathType Leaf)) {
        throw 'Prebuilt catalog is missing from the release package.'
    }
    $PackLength = (Get-Item -LiteralPath $PackPath).Length
    if ($PackLength -lt 13 -or $PackLength -gt 4194304) {
        throw 'Prebuilt catalog exceeds its 4 MiB file bound or is truncated.'
    }
    $Pack = [IO.File]::ReadAllBytes($PackPath)
    if ([Text.Encoding]::ASCII.GetString($Pack, 0, 8) -cne 'NFCPBCAT') {
        throw 'Prebuilt catalog magic differs.'
    }
    $HeaderLength = [BitConverter]::ToUInt32($Pack, 8)
    if ($HeaderLength -lt 1 -or $HeaderLength -gt 1048576 -or $HeaderLength -gt $Pack.Length - 12) {
        throw 'Prebuilt catalog header bound differs.'
    }
    try {
        $HeaderText = [Text.UTF8Encoding]::new($false, $true).GetString($Pack, 12, [int]$HeaderLength)
        $Header = $HeaderText | ConvertFrom-Json -AsHashtable -Depth 16
    }
    catch { throw 'Prebuilt catalog header is invalid JSON or UTF-8.' }
    $BodyStart = 12 + [int]$HeaderLength
    $BodyLength = $Pack.Length - $BodyStart
    if ($Header.formatVersion -ne 1 -or $Header.body.length -ne $BodyLength) {
        throw 'Prebuilt catalog format or body length differs.'
    }
    $IndexPath = Join-Path $BuiltInRoot 'package-trust-index.json'
    if (-not (Test-Path -LiteralPath $IndexPath -PathType Leaf)) {
        throw 'Prebuilt catalog has no packaged trust index.'
    }
    $IndexHash = (Get-FileHash -LiteralPath $IndexPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($IndexHash -cne $ApprovedTrustIndexSha256 -or $Header.trustIndex.sha256 -cne $IndexHash) {
        throw 'Prebuilt catalog trust-index SHA-256 differs from the approved package.'
    }
    $Index = Get-Content -LiteralPath $IndexPath -Raw | ConvertFrom-Json -Depth 32
    foreach ($Key in @('trustIndexId', 'trustIndexVersion', 'trustAnchorBindingId')) {
        if ($Header.trustIndex[$Key] -cne [string]$Index.$Key) {
            throw 'Prebuilt catalog trust-index identity differs.'
        }
    }
    $ExpectedBundles = @($Index.bundles | ForEach-Object { [string]$_.bundleDirectory } | Sort-Object -CaseSensitive)
    $ActualBundles = @($Header.bundles | ForEach-Object { [string]$_.bundleDirectory })
    if ($ExpectedBundles.Count -ne $ActualBundles.Count -or
        (Compare-Object $ExpectedBundles $ActualBundles -CaseSensitive)) {
        throw 'Prebuilt catalog bundle set differs from the packaged trust index.'
    }

    function Assert-CarriedBytes($Range, [string]$FilePath, [string]$HashField, [ref]$NextOffset) {
        $Start = [long]$Range.offset
        $Length = [long]$Range.length
        if ($Start -ne $NextOffset.Value -or $Length -lt 1 -or $Start -gt $BodyLength -or
            $Length -gt $BodyLength - $Start -or -not (Test-Path -LiteralPath $FilePath -PathType Leaf)) {
            throw 'Prebuilt catalog carried range is missing or outside the body.'
        }
        $File = Get-Item -LiteralPath $FilePath
        if ($File.Length -ne $Length) {
            throw 'Prebuilt catalog carried file length differs from packaged JSON.'
        }
        $Bytes = [byte[]]::new([int]$Length)
        [Array]::Copy($Pack, $BodyStart + [int]$Start, $Bytes, 0, [int]$Length)
        $CarriedHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes)).ToLowerInvariant()
        $FileHash = (Get-FileHash -LiteralPath $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($CarriedHash -cne [string]$Range[$HashField] -or $FileHash -cne $CarriedHash) {
            throw 'Prebuilt catalog carried bytes differ from packaged JSON or manifest hash.'
        }
        $NextOffset.Value += $Length
    }

    $Offset = 0L
    foreach ($Bundle in @($Header.bundles)) {
        $Trust = @($Index.bundles | Where-Object { $_.bundleDirectory -ceq $Bundle.bundleDirectory })
        if ($Trust.Count -ne 1 -or $Bundle.bundleVersion -cne [string]$Trust[0].bundleVersion -or
            $Bundle.contentHash -cne [string]$Trust[0].contentHash) {
            throw 'Prebuilt catalog bundle identity differs from the packaged trust index.'
        }
        $BundleRoot = Join-Path $BuiltInRoot ([string]$Bundle.bundleDirectory)
        $ManifestPath = Join-Path $BundleRoot 'profile-bundle.json'
        $Manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json -Depth 32
        $ExpectedDocuments = @($Manifest.entries | Where-Object {
            $_.kind -in @('firmware-family', 'composition-profile')
        } | ForEach-Object { [string]$_.entryId } | Sort-Object -CaseSensitive)
        $ActualDocuments = @($Bundle.documents | ForEach-Object { [string]$_.entryId })
        if ($ExpectedDocuments.Count -ne $ActualDocuments.Count -or
            (Compare-Object $ExpectedDocuments $ActualDocuments -CaseSensitive)) {
            throw 'Prebuilt catalog document set differs from the packaged manifest.'
        }
        foreach ($Document in @($Bundle.documents)) {
            $Entry = @($Manifest.entries | Where-Object { $_.entryId -ceq $Document.entryId })
            if ($Entry.Count -ne 1 -or $Document.kind -cne [string]$Entry[0].kind -or
                $Document.path -cne [string]$Entry[0].path -or
                $Document.schemaId -cne [string]$Entry[0].schemaId -or
                $Document.contentHash -cne [string]$Entry[0].contentHash) {
                throw 'Prebuilt catalog document identity differs from the packaged manifest.'
            }
            Assert-SafeProfileBundlePath -RelativePath ([string]$Document.path)
            $DocumentPath = Join-Path $BundleRoot ([string]$Document.path).Replace('/', [IO.Path]::DirectorySeparatorChar)
            Assert-CarriedBytes $Document $DocumentPath 'contentHash' ([ref]$Offset)
        }
        Assert-CarriedBytes $Bundle.manifest $ManifestPath 'sha256' ([ref]$Offset)
    }
    if ($Offset -ne $BodyLength) {
        throw 'Prebuilt catalog body has omitted or trailing bytes.'
    }
    $Body = [byte[]]::new($BodyLength)
    [Array]::Copy($Pack, $BodyStart, $Body, 0, $BodyLength)
    $BodyHash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Body)).ToLowerInvariant()
    if ($Header.body.sha256 -cne $BodyHash) {
        throw 'Prebuilt catalog body SHA-256 differs.'
    }
}

function Get-ReleaseProductVersion {
    param([Parameter(Mandatory = $true)][object]$Manifest)

    $VersionText = if ($Manifest.PSObject.Properties.Name -contains 'version') {
        [string]$Manifest.version
    }
    else { ([string]$Manifest.sourceTag) -replace '^v', '' }
    if ($VersionText -notmatch '^\d+\.\d+\.\d+(?:-g\.(?:0|[1-9]\d*))?$' -or
        [string]$Manifest.sourceTag -ne "v$VersionText") {
        throw 'Release product version and source tag are inconsistent.'
    }
    return [version]($VersionText.Split('-')[0])
}

function Get-ExpectedCatalogProbeAdmissionSource {
    param([Parameter(Mandatory = $true)][version]$ProductVersion)

    # 1.3.0 loads production firmware from the embedded IC files, earlier packages from the prebuilt pack.
    if ($ProductVersion -ge [version]'1.3.0') { return 'embedded-ic' }
    return 'prebuilt'
}

function Assert-PublicReferenceInventory {
    param(
        [Parameter(Mandatory = $true)]$Manifest,
        [version]$ProductVersion
    )

    $PublicManifestPath = 'reference/docs/references/confidential-references.json'
    $PublicManifestEntries = @($Manifest.files | Where-Object { [string]$_.path -ceq $PublicManifestPath })
    if ($PublicManifestEntries.Count -ne 1 -or [string]$PublicManifestEntries[0].role -cne 'reference') {
        throw 'Release package must include the public confidential-reference manifest.'
    }
    # The packaged inventory must be the reviewed one: its identities resolve the private evidence.
    $PublishedSha256 = if ($null -ne $ProductVersion -and
        $PublishedPublicReferenceManifestSha256.ContainsKey($ProductVersion.ToString())) {
        [string]$PublishedPublicReferenceManifestSha256[$ProductVersion.ToString()]
    }
    elseif (Test-Path -LiteralPath $ApprovedPublicReferenceManifestPath -PathType Leaf) {
        Get-LowerSha256 -Path $ApprovedPublicReferenceManifestPath
    }
    else { '' }
    if ($PublishedSha256 -cnotmatch '^[0-9a-f]{64}$' -or [string]$PublicManifestEntries[0].sha256 -cne $PublishedSha256) {
        throw 'Release package public confidential-reference manifest differs from the reviewed manifest of its version.'
    }
    # Documents under reference/docs are Markdown or JSON. The Golden projection holds only the formats below,
    # and a file that is not firmware bytes must not carry a name that intake treats as a confidential kind.
    # Scripts, spreadsheets, documents and native sources are private material anywhere in the reference tree.
    $ForbiddenReferenceExtensions = @(
        '.bat', '.cmd', '.ps1', '.sh', '.xls', '.xlsx', '.doc', '.docx',
        '.c', '.cc', '.cpp', '.h', '.hpp', '.asm', '.s'
    )
    $AllowedGoldenExtensions = @('.bin', '.json', '.txt', '.config', '.md')
    $ConfidentialNameHints = @(
        'postbuild', 'post-build', 'post_build', 'mmap', 'memory-map', 'memory_map', 'fwconfig',
        'flashmap', 'flash-map', 'flash_map', 'flash-header', 'flash_header', 'flash header',
        'tp-header', 'tp_header', 'combiner'
    )
    foreach ($Entry in $Manifest.files) {
        $Path = [string]$Entry.path
        if ($Path.Contains('\')) {
            throw 'Release manifest paths must use forward slashes.'
        }
        $Extension = [IO.Path]::GetExtension($Path).ToLowerInvariant()
        $InReference = $Path.StartsWith('reference/', [StringComparison]::OrdinalIgnoreCase)
        if (($Path.StartsWith('reference/docs/', [StringComparison]::OrdinalIgnoreCase) -and
             $Extension -notin @('.md', '.json')) -or
            ($InReference -and $Extension -in $ForbiddenReferenceExtensions)) {
            throw "Release package contains confidential reference content: $Path"
        }
        if ($InReference -and
            -not $Path.StartsWith('reference/docs/', [StringComparison]::OrdinalIgnoreCase)) {
            if ($Path.StartsWith('reference/golden/', [StringComparison]::OrdinalIgnoreCase)) {
                $LeafName = ($Path -split '/')[-1].ToLowerInvariant()
                $NameIsConfidential = $Extension -cne '.bin' -and
                    @($ConfidentialNameHints | Where-Object { $LeafName.Contains($_) }).Count -gt 0
                if ($Extension -notin $AllowedGoldenExtensions -or $NameIsConfidential) {
                    throw "Release package contains confidential reference content: $Path"
                }
            }
            elseif ($Path -ine 'reference/README.txt') {
                throw "Release package contains confidential reference content: $Path"
            }
        }
    }
}

function Assert-CombinerRuntime {
    param([Parameter(Mandatory = $true)][string]$PackageRoot)

    # Independent pins: a self-consistent, substituted release manifest is insufficient.
    $RuntimePath = Join-Path $PackageRoot 'external-tools/legacy-combiner/1.14.0/vcruntime140.dll'
    if (-not (Test-Path -LiteralPath $RuntimePath -PathType Leaf) -or
        (Get-LowerSha256 $RuntimePath) -ne 'd5e4d9a3e835fa679450145d6a7d94e36573a509317111904d9b3712c30d9066') {
        throw 'Combiner runtime is missing or does not match the approved SHA-256.'
    }
    $CombinerPath = Join-Path $PackageRoot 'external-tools/legacy-combiner/1.14.0/Combiner.exe'
    if (-not (Test-Path -LiteralPath $CombinerPath -PathType Leaf) -or
        (Get-LowerSha256 $CombinerPath) -ne 'b4934e59aa009d217679dc3c8f2a2c515cbb67f5da02b118410551d45d225445') {
        throw 'Bundled Combiner does not match the approved SHA-256.'
    }
}

function Invoke-CombinerSmoke {
    param(
        [Parameter(Mandatory = $true)][string]$PackageRoot,
        [Parameter(Mandatory = $true)][string]$SmokeRoot
    )

    Assert-CombinerRuntime -PackageRoot $PackageRoot
    $GoldenPath = Join-Path $PackageRoot 'reference/golden/c021/expected/nt51927-expected-output.bin'
    $GoldenHash = '55e8f5ba3dc728954506160d52490f0d446cd4b99357da53fd41e76c3405669d'
    if (-not (Test-Path -LiteralPath $GoldenPath -PathType Leaf) -or
        (Get-LowerSha256 $GoldenPath) -ne $GoldenHash) {
        throw 'Bundled Combiner smoke Golden does not match the approved SHA-256.'
    }
    $RunDirectory = Join-Path ([IO.Path]::GetFullPath($SmokeRoot)) 'combiner-crc'
    if (Test-Path -LiteralPath $RunDirectory) {
        throw 'Combiner smoke staging directory already exists.'
    }
    New-Item -ItemType Directory -Path $RunDirectory | Out-Null
    $TargetPath = Join-Path $RunDirectory 'nt51927_fw.bin'
    $Process = $null
    try {
        Copy-Item -LiteralPath $GoldenPath -Destination $TargetPath
        $StartInfo = [Diagnostics.ProcessStartInfo]::new()
        $StartInfo.FileName = Join-Path $PackageRoot 'external-tools/legacy-combiner/1.14.0/Combiner.exe'
        $StartInfo.WorkingDirectory = $RunDirectory
        $StartInfo.UseShellExecute = $false
        $StartInfo.CreateNoWindow = $true
        $StartInfo.RedirectStandardOutput = $true
        $StartInfo.RedirectStandardError = $true
        # Existing Application CrcOnlyMode command and certified unchanged-output contract.
        foreach ($Argument in @('NT51927BASED_GEN_CRC_MODE', 'CRC32', $TargetPath, $TargetPath)) {
            $StartInfo.ArgumentList.Add($Argument)
        }
        $Process = [Diagnostics.Process]::Start($StartInfo)
        $Stdout = $Process.StandardOutput.ReadToEndAsync()
        $Stderr = $Process.StandardError.ReadToEndAsync()
        if (-not $Process.WaitForExit(30000)) {
            throw 'Bundled Combiner CRC smoke timed out after 30 seconds.'
        }
        if ($Process.ExitCode -ne 0) {
            throw "Bundled Combiner CRC smoke failed with exit code $($Process.ExitCode): $($Stdout.GetAwaiter().GetResult()) $($Stderr.GetAwaiter().GetResult())"
        }
        $StagedEntries = @(Get-ChildItem -LiteralPath $RunDirectory -Force -Recurse)
        if ($StagedEntries.Count -ne 1 -or $StagedEntries[0].FullName -ne $TargetPath -or
            (Get-LowerSha256 $TargetPath) -ne $GoldenHash -or
            (Get-LowerSha256 $GoldenPath) -ne $GoldenHash) {
            throw 'Bundled Combiner CRC smoke changed certified bytes, its source or the staging tree.'
        }
        Write-Host 'Bundled Combiner CRC smoke passed: certified output and source unchanged; no extra files.'
    }
    finally {
        if ($null -ne $Process) {
            if (-not $Process.HasExited) {
                $Process.Kill($true)
                $Process.WaitForExit()
            }
            $Process.Dispose()
        }
        Remove-Item -LiteralPath $RunDirectory -Recurse -Force
    }
}

function Get-ProfileBundleEntryArrayHash {
    param([Parameter(Mandatory = $true)][object[]]$Entries)

    $CanonicalEntries = @(
        $Entries |
            Sort-Object entryId, kind, path, schemaId, contentHash |
            ForEach-Object {
                [ordered]@{
                    contentHash = [string]$_.contentHash
                    entryId = [string]$_.entryId
                    kind = [string]$_.kind
                    path = [string]$_.path
                    schemaId = [string]$_.schemaId
                }
            }
    )
    $Canonical = ConvertTo-Json -InputObject $CanonicalEntries -Compress -Depth 4
    return [Convert]::ToHexString(
        [Security.Cryptography.SHA256]::HashData(
            [Text.Encoding]::UTF8.GetBytes($Canonical))).ToLowerInvariant()
}

function Assert-SafeProfileBundlePath {
    param([Parameter(Mandatory = $true)][string]$RelativePath)

    $Segments = @($RelativePath.Split('/'))
    if ([string]::IsNullOrWhiteSpace($RelativePath) -or
        [IO.Path]::IsPathRooted($RelativePath) -or
        $RelativePath.Contains('\') -or
        $RelativePath.Contains(':') -or
        @($Segments | Where-Object { [string]::IsNullOrWhiteSpace($_) -or $_ -in @('.', '..') }).Count -ne 0) {
        throw "Profile bundle contains an unsafe path '$RelativePath'."
    }
}

function Get-RelativePackagePath {
    param(
        [Parameter(Mandatory = $true)][string]$Root,
        [Parameter(Mandatory = $true)][string]$Path
    )

    return [IO.Path]::GetRelativePath($Root, $Path).Replace('\', '/')
}

function Assert-FileHash {
    param(
        [Parameter(Mandatory = $true)][string]$Root,
        [Parameter(Mandatory = $true)]$Entry
    )

    $path = Join-Path $Root ([string]$Entry.path).Replace('/', [IO.Path]::DirectorySeparatorChar)
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Manifest file is missing: $($Entry.path)"
    }

    $actual = Get-LowerSha256 -Path $path
    if ($actual -ne [string]$Entry.sha256) {
        throw "Manifest hash mismatch: $($Entry.path)"
    }
}

function Get-CanonicalGoldenShape {
    param(
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$PackagedAllowlistSha256,
        [version]$ProductVersion
    )

    if ($PackagedAllowlistSha256 -ceq $ApprovedCanonicalGoldenAllowlistSha256) {
        return [pscustomobject]@{
            Sha256 = $ApprovedCanonicalGoldenAllowlistSha256
            Legacy = $false
            ProjectionFiles = 209
            PrivateReferences = 7
            PublicArtifacts = 167
        }
    }
    if ($PackagedAllowlistSha256 -ceq $LegacyCanonicalGoldenAllowlistSha256 -and
        $null -ne $ProductVersion -and $ProductVersion -lt [version]'1.2.2') {
        return [pscustomobject]@{
            Sha256 = $LegacyCanonicalGoldenAllowlistSha256
            Legacy = $true
            ProjectionFiles = 216
            PrivateReferences = 0
            PublicArtifacts = 174
        }
    }
    throw 'Release package canonical Golden allowlist identity or reference role differs from the approved authority.'
}

function Assert-CanonicalGoldenReference {
    param(
        [Parameter(Mandatory = $true)][string]$PackageRoot,
        [Parameter(Mandatory = $true)]$ReleaseManifest,
        [version]$ProductVersion
    )

    $PackagedAllowlistPath = Join-Path $PackageRoot $CanonicalGoldenAllowlistPackagePath
    $PackagedAllowlistSha256 = if (Test-Path -LiteralPath $PackagedAllowlistPath -PathType Leaf) {
        Get-LowerSha256 -Path $PackagedAllowlistPath
    }
    else { '' }
    $Shape = Get-CanonicalGoldenShape -PackagedAllowlistSha256 $PackagedAllowlistSha256 -ProductVersion $ProductVersion
    if (-not $Shape.Legacy -and
        (-not (Test-Path -LiteralPath $ApprovedCanonicalGoldenAllowlistPath -PathType Leaf) -or
         (Get-LowerSha256 -Path $ApprovedCanonicalGoldenAllowlistPath) -cne $ApprovedCanonicalGoldenAllowlistSha256)) {
        throw 'Protected smoke does not have the exact approved canonical Golden allowlist.'
    }
    $AllowlistEntries = @($ReleaseManifest.files | Where-Object {
        [string]$_.path -ceq $CanonicalGoldenAllowlistPackagePath
    })
    if ($AllowlistEntries.Count -ne 1 -or
        [string]$AllowlistEntries[0].role -cne 'reference' -or
        [string]$AllowlistEntries[0].sha256 -cne $Shape.Sha256) {
        throw 'Release package canonical Golden allowlist identity or reference role differs from the approved authority.'
    }

    $Allowlist = Get-Content -LiteralPath $PackagedAllowlistPath -Raw | ConvertFrom-Json -Depth 100
    if ($Allowlist.schemaVersion -ne '1.1' -or
        $Allowlist.policyId -ne 'canonical-reference-v1' -or
        $Allowlist.authorizedForVersion -ne '1.1.4' -or
        $Allowlist.releaseStatus -ne 'human-gated-allowlist' -or
        $Allowlist.authorityLimits.runtimeSupportPromotion -ne $false -or
        $Allowlist.authorityLimits.fullByteParityClaim -ne $false -or
        [int]$Allowlist.selectionSummary.caseCount -ne 40 -or
        [int]$Allowlist.selectionSummary.directGoldenCount -ne 25 -or
        [int]$Allowlist.selectionSummary.directInputEvidenceCount -ne 3 -or
        [int]$Allowlist.selectionSummary.factScopedAliasCount -ne 12 -or
        [int]$Allowlist.selectionSummary.artifactDeclarationCount -ne 177 -or
        [int]$Allowlist.selectionSummary.uniqueArtifactPathCount -ne 174) {
        throw 'Release package canonical Golden allowlist semantics differ from the approved 40-case scope.'
    }
    $CanonicalReadmePackagePath = "$CanonicalGoldenPackagePrefix/README.md"
    $CanonicalReadmePath = Join-Path $PackageRoot $CanonicalReadmePackagePath
    $CanonicalReadmeEntries = @($ReleaseManifest.files | Where-Object {
        [string]$_.path -ceq $CanonicalReadmePackagePath
    })
    if ($CanonicalReadmeEntries.Count -ne 1 -or
        [string]$CanonicalReadmeEntries[0].role -cne 'reference' -or
        [string]$Allowlist.canonicalReadmeSha256 -cnotmatch '^[0-9a-f]{64}$' -or
        [string]$CanonicalReadmeEntries[0].sha256 -cne [string]$Allowlist.canonicalReadmeSha256 -or
        (Get-LowerSha256 -Path $CanonicalReadmePath) -cne [string]$Allowlist.canonicalReadmeSha256) {
        throw 'Release package canonical Golden README exact bytes or reference role differ.'
    }

    $ProjectionPackagePath = "$CanonicalGoldenPackagePrefix/manifest.json"
    $ProjectionPath = Join-Path $PackageRoot $ProjectionPackagePath
    $ProjectionEntries = @($ReleaseManifest.files | Where-Object {
        [string]$_.path -ceq $ProjectionPackagePath
    })
    if ($ProjectionEntries.Count -ne 1 -or [string]$ProjectionEntries[0].role -cne 'reference') {
        throw 'Release package canonical Golden projection manifest must have reference role.'
    }
    $Projection = Get-Content -LiteralPath $ProjectionPath -Raw | ConvertFrom-Json -Depth 100
    if ($Projection.schemaVersion -ne '1.0' -or
        $Projection.payloadClass -ne 'owner-approved-golden' -or
        $Projection.binaryPayloadsIncluded -ne $true -or
        $Projection.inventoryScope -ne 'release-canonical-v1' -or
        @($Projection.cases).Count -ne 40) {
        throw 'Release package canonical Golden projection manifest has invalid scope.'
    }
    $ProjectionCases = @{}
    $SortedCaseIds = [string[]]@($Allowlist.cases | ForEach-Object { [string]$_.caseId })
    [Array]::Sort($SortedCaseIds, [StringComparer]::Ordinal)
    foreach ($Entry in $Projection.cases) {
        $CaseId = [string]$Entry.caseId
        if ([string]::IsNullOrWhiteSpace($CaseId) -or $ProjectionCases.ContainsKey($CaseId)) {
            throw "Release package canonical Golden projection has invalid or duplicate case '$CaseId'."
        }
        $CaseOrdinal = [Array]::IndexOf($SortedCaseIds, $CaseId) + 1
        $ExpectedKey = 'c{0:D3}' -f $CaseOrdinal
        if ($CaseOrdinal -eq 0 -or [string]$Entry.caseKey -cne $ExpectedKey -or
            [string]$Entry.packageManifestPath -cne "$CanonicalGoldenPackagePrefix/$ExpectedKey/provenance/case.json") {
            throw "Release package canonical Golden projection has invalid case key for '$CaseId'."
        }
        $ProjectionCases[$CaseId] = $Entry
    }
    $ProjectionFiles = @{}
    $ProjectionDestinations = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($File in $Projection.files) {
        $RepositoryPath = [string]$File.repositoryPath
        $PackagePath = [string]$File.packagePath
        if ($ProjectionFiles.ContainsKey($RepositoryPath) -or
            -not $ProjectionDestinations.Add($PackagePath) -or
            -not $PackagePath.StartsWith("$CanonicalGoldenPackagePrefix/", [StringComparison]::Ordinal)) {
            throw 'Release package canonical Golden projection has duplicate or invalid file mapping.'
        }
        $ProjectionFiles[$RepositoryPath] = $File
    }
    if ($ProjectionFiles.Count -ne $Shape.ProjectionFiles -or
        [string]$ProjectionFiles['testdata/golden/canonical/README.md'].packagePath -cne $CanonicalReadmePackagePath -or
        [string]$ProjectionFiles['testdata/golden/release-canonical-v1.json'].packagePath -cne $CanonicalGoldenAllowlistPackagePath) {
        throw 'Release package canonical Golden projection file mapping differs from the approved scope.'
    }

    $SelectedCases = @{}
    $ExpectedCanonicalFiles = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    [void]$ExpectedCanonicalFiles.Add('README.md')
    [void]$ExpectedCanonicalFiles.Add('manifest.json')
    [void]$ExpectedCanonicalFiles.Add('release-canonical-v1.json')
    $UsedProjectionSources = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    [void]$UsedProjectionSources.Add('testdata/golden/canonical/README.md')
    [void]$UsedProjectionSources.Add('testdata/golden/release-canonical-v1.json')
    $ExpectedArtifacts = @{}
    $ArtifactDeclarationCount = 0
    $PrivateReferenceCount = 0
    $DirectInputEvidenceCount = 0
    foreach ($ApprovedCase in $Allowlist.cases) {
        $CaseId = [string]$ApprovedCase.caseId
        if ([string]::IsNullOrWhiteSpace($CaseId) -or $SelectedCases.ContainsKey($CaseId)) {
            throw "Release package canonical Golden allowlist has invalid or duplicate case '$CaseId'."
        }
        if (-not $ProjectionCases.ContainsKey($CaseId) -or
            [string]$ProjectionCases[$CaseId].manifestPath -cne [string]$ApprovedCase.manifestPath) {
            throw "Release package canonical Golden projection differs for case '$CaseId'."
        }
        $SelectedCases[$CaseId] = $ApprovedCase
        $ProjectionCase = $ProjectionCases[$CaseId]
        $CaseRoot = ([string]$ApprovedCase.manifestPath) -replace '/provenance/case\.json$', ''
        $CaseSourcePath = "testdata/golden/canonical/$($ApprovedCase.manifestPath)"
        if ($CaseRoot -ceq [string]$ApprovedCase.manifestPath -or
            -not $ProjectionFiles.ContainsKey($CaseSourcePath)) {
            throw "Release package canonical Golden projection differs for case '$CaseId'."
        }
        $CasePackagePath = [string]$ProjectionFiles[$CaseSourcePath].packagePath
        if ($CasePackagePath -cne [string]$ProjectionCase.packageManifestPath -or
            [string]$ProjectionFiles[$CaseSourcePath].caseId -cne $CaseId) {
            throw "Release package canonical Golden projection differs for case '$CaseId'."
        }
        [void]$UsedProjectionSources.Add($CaseSourcePath)
        [void]$ExpectedCanonicalFiles.Add($CasePackagePath.Substring($CanonicalGoldenPackagePrefix.Length + 1))
        $CaseManifestPath = Join-Path $PackageRoot $CasePackagePath
        $CaseEntries = @($ReleaseManifest.files | Where-Object { [string]$_.path -ceq $CasePackagePath })
        if ($CaseEntries.Count -ne 1 -or
            [string]$CaseEntries[0].role -cne 'reference' -or
            [string]$ApprovedCase.manifestSha256 -cnotmatch '^[0-9a-f]{64}$' -or
            [string]$CaseEntries[0].sha256 -cne [string]$ApprovedCase.manifestSha256 -or
            (Get-LowerSha256 -Path $CaseManifestPath) -cne [string]$ApprovedCase.manifestSha256) {
            throw "Release package canonical case manifest '$CaseId' exact bytes or reference role differ."
        }
        $Case = Get-Content -LiteralPath $CaseManifestPath -Raw | ConvertFrom-Json -Depth 100
        $CaseDirectEvidence = if ($Case.PSObject.Properties.Name -contains 'directEvidence') {
            $Case.directEvidence
        }
        else { $false }
        if ([string]$Case.caseId -cne $CaseId -or
            [string]$Case.workflow -cne [string]$ApprovedCase.workflow -or
            [string]$Case.testDisposition.kind -cne [string]$ApprovedCase.testDispositionKind -or
            $Case.directGolden -ne $ApprovedCase.directGolden -or
            $CaseDirectEvidence -ne $ApprovedCase.directEvidence) {
            throw "Release package canonical case '$CaseId' identity, disposition, or direct/alias kind drifted."
        }
        if ($ApprovedCase.directGolden -eq $false -and $ApprovedCase.directEvidence -eq $false) {
            if (($Case.alias | ConvertTo-Json -Compress -Depth 20) -cne
                ($ApprovedCase.alias | ConvertTo-Json -Compress -Depth 20) -or
                @($ApprovedCase.artifacts).Count -ne 0) {
                throw "Release package canonical alias '$CaseId' differs from the approved fact scope."
            }
            continue
        }
        if ($ApprovedCase.directGolden -eq $false -and
            ($ApprovedCase.directEvidence -ne $true -or
             $Case.testDisposition.kind -ne 'input-only-evidence' -or
             @($Case.artifacts | Where-Object { $_.role -ne 'input' }).Count -ne 0 -or
             @($Case.artifacts).Count -eq 0)) {
            throw "Release package canonical direct input evidence '$CaseId' must declare only input artifacts."
        }
        if ($ApprovedCase.directEvidence -eq $true) { $DirectInputEvidenceCount++ }
        $CanonicalArtifacts = @{}
        foreach ($Artifact in $Case.artifacts) {
            $CanonicalArtifacts[[string]$Artifact.artifactId] = $Artifact
        }
        foreach ($ApprovedArtifact in $ApprovedCase.artifacts) {
            $ArtifactId = [string]$ApprovedArtifact.artifactId
            $CanonicalArtifact = $CanonicalArtifacts[$ArtifactId]
            $Storage = if ($null -ne $CanonicalArtifact -and $CanonicalArtifact.PSObject.Properties.Name -contains 'storage') { [string]$CanonicalArtifact.storage } else { '' }
            $ApprovedStorage = if ($ApprovedArtifact.PSObject.Properties.Name -contains 'storage') { [string]$ApprovedArtifact.storage } else { '' }
            if ($null -eq $CanonicalArtifact -or
                ($Storage -cne '' -and $Storage -cne $ApprovedStorage) -or
                [string]$CanonicalArtifact.role -cne [string]$ApprovedArtifact.role -or
                [string]$CanonicalArtifact.path -cne [string]$ApprovedArtifact.path -or
                [long]$CanonicalArtifact.size -ne [long]$ApprovedArtifact.size -or
                [string]$CanonicalArtifact.sha256 -cne [string]$ApprovedArtifact.sha256) {
                throw "Release package canonical artifact '$CaseId/$ArtifactId' differs from the approved declaration."
            }
            $ArtifactDeclarationCount++
            if ($ApprovedArtifact.PSObject.Properties.Name -contains 'storage') {
                if ($ApprovedStorage -cne 'private-reference' -or [string]$ApprovedArtifact.role -cne 'provenance' -or
                    $ProjectionFiles.ContainsKey("testdata/golden/canonical/$($ApprovedArtifact.path)")) {
                    throw 'Private canonical provenance must remain outside the package projection.'
                }
                $PrivateReferenceCount++
                continue
            }
            $ArtifactRelativePath = [string]$ApprovedArtifact.path
            if ($ExpectedArtifacts.ContainsKey($ArtifactRelativePath)) {
                $Existing = $ExpectedArtifacts[$ArtifactRelativePath]
                if ([long]$Existing.size -ne [long]$ApprovedArtifact.size -or
                    [string]$Existing.sha256 -cne [string]$ApprovedArtifact.sha256) {
                    throw "Release package canonical artifact path '$ArtifactRelativePath' has conflicting declarations."
                }
            }
            else {
                $ExpectedArtifacts[$ArtifactRelativePath] = $ApprovedArtifact
                $ArtifactSourcePath = "testdata/golden/canonical/$ArtifactRelativePath"
                if (-not $ProjectionFiles.ContainsKey($ArtifactSourcePath)) {
                    throw "Release package canonical Golden projection omits artifact '$ArtifactRelativePath'."
                }
                $ArtifactPackagePath = [string]$ProjectionFiles[$ArtifactSourcePath].packagePath
                $WithinCase = if ($ArtifactRelativePath.StartsWith("$CaseRoot/", [StringComparison]::Ordinal)) {
                    $ArtifactRelativePath.Substring($CaseRoot.Length + 1)
                } else { '' }
                if ($ArtifactPackagePath -cne "$CanonicalGoldenPackagePrefix/$($ProjectionCase.caseKey)/$WithinCase" -or
                    [string]$ProjectionFiles[$ArtifactSourcePath].caseId -cne $CaseId) {
                    throw "Release package canonical Golden projection differs for artifact '$ArtifactRelativePath'."
                }
                [void]$UsedProjectionSources.Add($ArtifactSourcePath)
                [void]$ExpectedCanonicalFiles.Add($ArtifactPackagePath.Substring($CanonicalGoldenPackagePrefix.Length + 1))
            }
        }
        if ($CanonicalArtifacts.Count -ne @($ApprovedCase.artifacts).Count) {
            throw "Release package canonical case '$CaseId' has an omitted or extra artifact declaration."
        }
    }
    if ($ProjectionCases.Count -ne $SelectedCases.Count -or $UsedProjectionSources.Count -ne $ProjectionFiles.Count) {
        throw 'Release package canonical Golden projection contains an unapproved case.'
    }
    foreach ($ApprovedCase in $Allowlist.cases) {
        if ($ApprovedCase.directGolden -eq $true -or $ApprovedCase.directEvidence -eq $true) { continue }
        $SourceCaseId = [string]$ApprovedCase.alias.sourceCaseId
        $Source = $SelectedCases[$SourceCaseId]
        if ($null -eq $Source -or
            -not (($Source.directGolden -eq $true -and $Source.directEvidence -eq $false) -or
                ($Source.directGolden -eq $false -and $Source.directEvidence -eq $true -and
                 $Source.testDispositionKind -ceq 'input-only-evidence')) -or
            [string]$Source.workflow -cne [string]$ApprovedCase.workflow) {
            throw "Release package canonical alias '$($ApprovedCase.caseId)' lacks its exact same-workflow direct evidence source."
        }
    }
    if ($SelectedCases.Count -ne 40 -or
        $DirectInputEvidenceCount -ne 3 -or
        $ArtifactDeclarationCount -ne 177 -or
        $PrivateReferenceCount -ne $Shape.PrivateReferences -or
        $ExpectedArtifacts.Count -ne $Shape.PublicArtifacts) {
        throw 'Release package canonical Golden counts differ from the approved scope.'
    }

    $CanonicalRoot = Join-Path $PackageRoot $CanonicalGoldenPackagePrefix
    $ActualCanonicalFiles = @(
        Get-ChildItem -LiteralPath $CanonicalRoot -File -Recurse |
            ForEach-Object { [IO.Path]::GetRelativePath($CanonicalRoot, $_.FullName).Replace('\', '/') } |
            Sort-Object
    )
    $ExpectedCanonicalFileArray = @($ExpectedCanonicalFiles | Sort-Object)
    if (Compare-Object -ReferenceObject $ExpectedCanonicalFileArray -DifferenceObject $ActualCanonicalFiles) {
        throw 'Release package canonical Golden tree contains omitted or unapproved files.'
    }

    foreach ($ArtifactRelativePath in $ExpectedArtifacts.Keys) {
        $ApprovedArtifact = $ExpectedArtifacts[$ArtifactRelativePath]
        $ArtifactPackagePath = [string]$ProjectionFiles["testdata/golden/canonical/$ArtifactRelativePath"].packagePath
        $ExpectedRole = if ($ArtifactRelativePath.EndsWith('.bin', [StringComparison]::OrdinalIgnoreCase)) {
            'goldenFixture'
        }
        else { 'reference' }
        $Entries = @($ReleaseManifest.files | Where-Object { [string]$_.path -ceq $ArtifactPackagePath })
        $ArtifactPath = Join-Path $PackageRoot $ArtifactPackagePath
        if ($Entries.Count -ne 1 -or
            [string]$Entries[0].role -cne $ExpectedRole -or
            [long]$Entries[0].size -ne [long]$ApprovedArtifact.size -or
            [string]$Entries[0].sha256 -cne [string]$ApprovedArtifact.sha256 -or
            -not (Test-Path -LiteralPath $ArtifactPath -PathType Leaf) -or
            (Get-Item -LiteralPath $ArtifactPath).Length -ne [long]$ApprovedArtifact.size -or
            (Get-LowerSha256 -Path $ArtifactPath) -cne [string]$ApprovedArtifact.sha256) {
            throw "Release package canonical artifact '$ArtifactRelativePath' has incorrect bytes or role."
        }
        if (($ArtifactRelativePath.EndsWith('.bat', [StringComparison]::OrdinalIgnoreCase) -or
             $ArtifactRelativePath.EndsWith('.config', [StringComparison]::OrdinalIgnoreCase)) -and
            $ExpectedRole -cne 'reference') {
            throw "Release package provenance '$ArtifactRelativePath' must remain inert reference material."
        }
    }

}

function Assert-AssetFileName {
    param(
        [Parameter(Mandatory = $true)][string]$AssetName,
        [Parameter(Mandatory = $true)][string]$AssetKind
    )

    if ([string]::IsNullOrWhiteSpace($AssetName) -or
        -not [string]::Equals([IO.Path]::GetFileName($AssetName), $AssetName, [StringComparison]::Ordinal)) {
        throw "Release manifest has an unsafe $AssetKind asset name '$AssetName'."
    }
}

function Assert-DeclaredSubjectHashes {
    param(
        [Parameter(Mandatory = $true)][object[]]$ManifestEntries,
        [Parameter(Mandatory = $true)][object[]]$Subjects,
        [Parameter(Mandatory = $true)][string]$ArtifactKind
    )

    $expected = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $ManifestEntries) {
        $path = [string]$entry.path
        if (-not $expected.TryAdd($path, [string]$entry.sha256)) {
            throw "Release manifest repeats file '$path'."
        }
    }

    $actual = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($subject in $Subjects) {
        $path = [string]$subject.name
        if (-not $actual.TryAdd($path, [string]$subject.sha256)) {
            throw "$ArtifactKind repeats subject '$path'."
        }
    }

    if ($expected.Count -ne $actual.Count) {
        throw "$ArtifactKind subjects do not match the release manifest."
    }

    foreach ($path in $expected.Keys) {
        $actualHash = $null
        if (-not $actual.TryGetValue($path, [ref]$actualHash) -or $actualHash -ne $expected[$path]) {
            throw "$ArtifactKind subject hash mismatch: $path"
        }
    }
}

function Assert-ReleaseSidecars {
    param(
        [Parameter(Mandatory = $true)][string]$PackageRoot,
        [Parameter(Mandatory = $true)][string]$PackageDirectory,
        [Parameter(Mandatory = $true)]$Manifest,
        [Parameter(Mandatory = $true)][version]$ProductVersion
    )

    Assert-AssetFileName -AssetName ([string]$Manifest.sbomAsset) -AssetKind 'SBOM'
    Assert-AssetFileName -AssetName ([string]$Manifest.provenanceAsset) -AssetKind 'provenance'
    if (-not ([string]$Manifest.sbomAsset).EndsWith('.spdx.json', [StringComparison]::Ordinal) -or
        -not ([string]$Manifest.provenanceAsset).EndsWith('.provenance.json', [StringComparison]::Ordinal)) {
        throw 'Release manifest sidecar names do not match the required SBOM/provenance suffixes.'
    }

    $expectedPackageName = "NvtFwCombiner-$($Manifest.sourceTag)-win-x64"
    if (-not [string]::Equals((Split-Path -Leaf $PackageRoot), $expectedPackageName, [StringComparison]::Ordinal)) {
        throw "Release package root does not match manifest source tag '$($Manifest.sourceTag)'."
    }

    $sbomPath = Join-Path $PackageDirectory ([string]$Manifest.sbomAsset)
    $provenancePath = Join-Path $PackageDirectory ([string]$Manifest.provenanceAsset)
    if (-not (Test-Path -LiteralPath $sbomPath -PathType Leaf)) {
        throw "Release SBOM sidecar is missing: $($Manifest.sbomAsset)"
    }
    if (-not (Test-Path -LiteralPath $provenancePath -PathType Leaf)) {
        throw "Release provenance sidecar is missing: $($Manifest.provenanceAsset)"
    }

    $sbom = Get-Content -LiteralPath $sbomPath -Raw | ConvertFrom-Json
    if ($sbom.spdxVersion -ne 'SPDX-2.3' -or
        $sbom.name -ne $expectedPackageName -or
        -not ([string]$sbom.documentNamespace).EndsWith("/$($Manifest.sourceTag)/$($Manifest.sbomAsset)", [StringComparison]::Ordinal)) {
        throw 'Release SBOM identity does not match the package manifest.'
    }
    $sbomPackages = @($sbom.packages)
    if ($ProductVersion -ge [version]'1.3.0') {
        if ($sbomPackages.Count -lt 2) { throw 'Release SBOM has no dependencies.' }
        $sbomPackages = @($sbomPackages | Where-Object SPDXID -CEQ 'SPDXRef-Package-NvtFwCombiner')
    }
    if ($sbomPackages.Count -ne 1 -or
        $sbomPackages[0].name -ne $Manifest.product -or
        $sbomPackages[0].versionInfo -ne $Manifest.version) {
        throw 'Release SBOM package metadata does not match the package manifest.'
    }

    $sbomSubjects = @($sbom.files | ForEach-Object {
        $sha256 = @($_.checksums | Where-Object { $_.algorithm -eq 'SHA256' })
        if ($sha256.Count -ne 1) {
            throw "Release SBOM has an invalid SHA-256 declaration for '$($_.fileName)'."
        }
        [pscustomobject]@{ name = [string]$_.fileName; sha256 = [string]$sha256[0].checksumValue }
    })
    Assert-DeclaredSubjectHashes -ManifestEntries @($Manifest.files) -Subjects $sbomSubjects -ArtifactKind 'Release SBOM'

    $provenance = Get-Content -LiteralPath $provenancePath -Raw | ConvertFrom-Json
    $ExpectedBuilder = if ([string]$Manifest.schemaVersion -eq '1.3') {
        'scripts/package.ps1 manual-only operator build'
    }
    else {
        'GitHub Actions / scripts/package.ps1'
    }
    if ($provenance.schemaVersion -ne '1.0' -or
        $provenance.product -ne $Manifest.product -or
        $provenance.version -ne $Manifest.version -or
        $provenance.sourceCommit -ne $Manifest.sourceCommit -or
        $provenance.sourceTag -ne $Manifest.sourceTag -or
        $provenance.builder -ne $ExpectedBuilder -or
        $provenance.runtimeIdentifier -ne $Manifest.runtimeIdentifier) {
        throw 'Release provenance identity does not match the package manifest.'
    }
    Assert-DeclaredSubjectHashes -ManifestEntries @($Manifest.files) -Subjects @($provenance.subjects) -ArtifactKind 'Release provenance'
}

$fullPackagePath = [IO.Path]::GetFullPath($PackagePath)
if (-not (Test-Path -LiteralPath $fullPackagePath -PathType Leaf)) {
    throw "Release package was not found: $fullPackagePath"
}
if (-not $fullPackagePath.EndsWith('.zip', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Release smoke requires a .zip package.'
}
$packageBytes = (Get-Item -LiteralPath $fullPackagePath).Length
if ($packageBytes -gt $MaximumPackageBytes) {
    throw "Release package size $packageBytes exceeds the owner-approved maximum $MaximumPackageBytes bytes."
}

$smokeRoot = Join-Path ([IO.Path]::GetTempPath()) "nvt-fw-combiner-release-smoke-$([guid]::NewGuid().ToString('N'))"
$extractRoot = Join-Path $smokeRoot 'extract'
$packageRoot = $null

try {
    New-Item -ItemType Directory -Force -Path $extractRoot | Out-Null
    Expand-Archive -LiteralPath $fullPackagePath -DestinationPath $extractRoot -Force

    $topLevelDirectories = @(Get-ChildItem -LiteralPath $extractRoot -Directory)
    $topLevelFiles = @(Get-ChildItem -LiteralPath $extractRoot -File)
    if ($topLevelDirectories.Count -ne 1 -or $topLevelFiles.Count -ne 0) {
        throw 'Release ZIP must contain exactly one top-level package directory.'
    }

    $packageRoot = $topLevelDirectories[0].FullName
    $RequiredPackagePaths = @(
        @(
            'NvtFwCombiner.exe',
            'external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe',
            'RELEASE-MANIFEST.json',
            'SHA256SUMS.txt',
            'README.txt',
            'LICENSE.txt',
            'licenses/Nvt.Core/LICENSE',
            'THIRD-PARTY-NOTICES.txt'
        ) + @([string]$ApprovedCanonicalCapabilityPolicyPackageContract.path)
    )
    foreach ($requiredPath in $RequiredPackagePaths) {
        if (-not (Test-Path -LiteralPath (Join-Path $packageRoot $requiredPath) -PathType Leaf)) {
            throw "Release package is missing required file '$requiredPath'."
        }
    }

    $applicationPath = Join-Path $packageRoot 'NvtFwCombiner.exe'
    $applicationBytes = (Get-Item -LiteralPath $applicationPath).Length
    if ($applicationBytes -gt $MaximumApplicationBytes) {
        throw "Release application size $applicationBytes exceeds the owner-approved maximum $MaximumApplicationBytes bytes."
    }

    $forbiddenFiles = @(
        Get-ChildItem -LiteralPath $packageRoot -File -Recurse | Where-Object {
            $_.Extension -in @('.pdb', '.cs', '.csproj', '.sln', '.py', '.pyc') -or
            (Get-RelativePackagePath -Root $packageRoot -Path $_.FullName) -match '^(refcode|src|tests)/'
        }
    )
    if ($forbiddenFiles.Count -gt 0) {
        $paths = $forbiddenFiles | ForEach-Object { Get-RelativePackagePath -Root $packageRoot -Path $_.FullName }
        throw "Release package contains forbidden files: $($paths -join ', ')"
    }

    $manifestPath = Join-Path $packageRoot 'RELEASE-MANIFEST.json'
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($null -eq $manifest.files -or $manifest.files.Count -eq 0) {
        throw 'Release manifest has no file entries.'
    }
    if (Test-Path -LiteralPath (Join-Path $packageRoot 'NvtFwCombiner.Bootstrap.exe') -PathType Leaf) {
        throw 'Immutable Bootstrap must remain outside every version update package.'
    }
    $LauncherEntries = @(
        $manifest.files | Where-Object {
            $_.path -eq 'launcher/NvtFwCombiner.Launcher.exe' -or $_.role -eq 'launcher'
        }
    )
    $ManifestSchemaVersion = if ($manifest.PSObject.Properties.Name -contains 'schemaVersion') {
        [string]$manifest.schemaVersion
    }
    else { $null }
    $ManifestLauncher = if ($manifest.PSObject.Properties.Name -contains 'launcher') {
        $manifest.launcher
    }
    else { $null }
    $ManifestDistributionMode = if ($manifest.PSObject.Properties.Name -contains 'distributionMode') {
        [string]$manifest.distributionMode
    }
    else { $null }
    $ManifestVersion = if ($manifest.PSObject.Properties.Name -contains 'version') {
        [string]$manifest.version
    }
    else { $null }
    $RequiresCombinerRuntime = $false
    $ExpectedAdmissionSource = $null
    $ProductVersion = $null
    if ($null -ne $ManifestVersion -or $manifest.PSObject.Properties.Name -contains 'sourceTag') {
        $ProductVersion = Get-ReleaseProductVersion $manifest
        $RequiresCombinerRuntime = $ProductVersion -ge [version]'1.1.8'
        if ($ProductVersion -ge [version]'1.1.13') {
            $ExpectedAdmissionSource = Get-ExpectedCatalogProbeAdmissionSource -ProductVersion $ProductVersion
        }
        # Every published package (up to 1.2.1) predates the public confidential-reference manifest.
        if ($ProductVersion -ge [version]'1.2.2') {
            Assert-PublicReferenceInventory -Manifest $manifest -ProductVersion $ProductVersion
        }
    }
    if (-not $RequiresCombinerRuntime) {
        # Packages before the runtime was required do not carry it.
        $ApprovedExternalToolPackagePaths = @($ApprovedExternalToolPackagePaths |
            Where-Object { $_ -ne 'external-tools/legacy-combiner/1.14.0/vcruntime140.dll' })
    }
    $ManifestProtocolVersion = if ($manifest.PSObject.Properties.Name -contains 'versionManagementProtocolVersion') {
        [int]$manifest.versionManagementProtocolVersion
    }
    else { 0 }
    $IsManualOnlyManifest = $ManifestSchemaVersion -eq '1.3'
    if ($IsManualOnlyManifest) {
        if ($ManifestDistributionMode -ne 'manual-only' -or
            $ManifestVersion -ne '1.1.0' -or
            [string]$manifest.sourceTag -ne 'v1.1.0' -or
            $ManifestProtocolVersion -ne 0 -or
            $null -ne $ManifestLauncher -or
            $LauncherEntries.Count -ne 0) {
            throw 'Release manifest manual-only identity is inconsistent.'
        }
        $ForbiddenManualOnlyEntries = @(
            $manifest.files | Where-Object {
                $Path = [string]$_.path
                $Role = [string]$_.role
                $Path -match '^(reference/|launcher/|deployment/|catalog/|registry/)' -or
                $Path -match '^(NvtFwCombiner\.Bootstrap\.exe|catalog(?:\.v[0-9]+)?\.json|registry(?:\.v[0-9]+)?\.json|update-catalog[^/]*\.json|update-source-registry[^/]*\.json)$' -or
                $Role -in @('reference', 'goldenFixture', 'launcher')
            }
        )
        if ($ForbiddenManualOnlyEntries.Count -ne 0) {
            throw 'Manual-only release package contains forbidden deployment or reference content.'
        }
    }
    elseif ($ManifestSchemaVersion -eq '1.2') {
        if ($ManifestProtocolVersion -ne 1 -or
            $null -eq $ManifestLauncher -or
            [int]$ManifestLauncher.protocolVersion -ne 1 -or
            [string]$ManifestLauncher.launcherVersion -notmatch '^\d+\.\d+\.\d+$' -or
            [string]$ManifestLauncher.executableRelativePath -ne 'launcher/NvtFwCombiner.Launcher.exe' -or
            $LauncherEntries.Count -ne 1 -or
            [string]$LauncherEntries[0].path -ne 'launcher/NvtFwCombiner.Launcher.exe' -or
            [string]$LauncherEntries[0].role -ne 'launcher' -or
            [long]$LauncherEntries[0].size -ne [long]$ManifestLauncher.size -or
            [string]$LauncherEntries[0].sha256 -ne [string]$ManifestLauncher.sha256) {
            throw 'Release manifest launcher identity is inconsistent.'
        }
    }
    elseif ($null -ne $ManifestSchemaVersion -and
        ($LauncherEntries.Count -ne 0 -or $null -ne $ManifestLauncher)) {
        throw 'Legacy release manifest must not declare managed launcher identity.'
    }
    if (-not $IsManualOnlyManifest -and
        $ManifestVersion -match '^(\d+)\.\d+\.\d+$' -and
        [int]$Matches[1] -ge 1 -and
        $ManifestSchemaVersion -ne '1.2') {
        throw 'Version 1.0.0 and newer require the managed launcher contract.'
    }

    if (@($manifest.files |
            Where-Object {
                $_.path -in $RetiredSupportPublicationPolicyPackagePaths -or
                $_.role -eq 'publicationPolicy'
            }).Count -ne 0) {
        throw 'Release manifest contains the retired support publication policy payload.'
    }

    $DeclaredCapabilityPolicyEntries = @(
        $manifest.files | Where-Object {
            $_.path -eq $ApprovedCanonicalCapabilityPolicyPackageContract.path -or
            $_.role -eq 'capabilityPolicy'
        }
    )
    if ($DeclaredCapabilityPolicyEntries.Count -ne 1 -or
        $DeclaredCapabilityPolicyEntries[0].path -ne
            $ApprovedCanonicalCapabilityPolicyPackageContract.path -or
        $DeclaredCapabilityPolicyEntries[0].role -ne
            $ApprovedCanonicalCapabilityPolicyPackageContract.role -or
        $DeclaredCapabilityPolicyEntries[0].sha256 -ne
            $ApprovedCanonicalCapabilityPolicyPackageContract.sha256) {
        throw 'Release manifest canonical capability policy identity is inconsistent.'
    }
    $CapabilityPolicyPath = Join-Path `
        $packageRoot `
        ([string]$ApprovedCanonicalCapabilityPolicyPackageContract.path).Replace(
            '/',
            [IO.Path]::DirectorySeparatorChar)
    if ((Get-LowerSha256 -Path $CapabilityPolicyPath) -ne
        [string]$ApprovedCanonicalCapabilityPolicyPackageContract.sha256) {
        throw 'Release package canonical capability policy does not match the approved SHA-256.'
    }

    $DeclaredExternalToolEntries = @(
        $manifest.files | Where-Object {
            ([string]$_.path).StartsWith('external-tools/', [StringComparison]::Ordinal) -or
            $_.role -eq 'externalTool'
        }
    )
    $InvalidExternalToolEntries = @(
        $DeclaredExternalToolEntries | Where-Object {
            -not ([string]$_.path).StartsWith('external-tools/', [StringComparison]::Ordinal) -or
            $_.role -ne 'externalTool'
        }
    )
    if ($InvalidExternalToolEntries.Count -ne 0) {
        throw 'Release manifest external-tool paths and roles are inconsistent.'
    }

    $DeclaredExternalToolPaths = @($DeclaredExternalToolEntries | ForEach-Object { [string]$_.path } | Sort-Object)
    if (Compare-Object -ReferenceObject $ApprovedExternalToolPackagePaths -DifferenceObject $DeclaredExternalToolPaths) {
        throw 'Release manifest external-tool files differ from the approved allowlist.'
    }
    if ($RequiresCombinerRuntime) {
        Assert-CombinerRuntime -PackageRoot $packageRoot
    }

    $DeclaredBuiltInProfileEntries = @(
        $manifest.files | Where-Object {
            ([string]$_.path).StartsWith('profiles/built-in/', [StringComparison]::Ordinal) -or
            $_.role -eq 'builtInProfile'
        }
    )
    if ($ExpectedAdmissionSource -eq 'embedded-ic') {
        if ($DeclaredBuiltInProfileEntries.Count -ne 0) {
            throw 'Embedded IC packages cannot contain loose built-in profiles.'
        }
    }
    else {
        if ($DeclaredBuiltInProfileEntries.Count -eq 0) {
            throw 'Release manifest has no materialized built-in profile files.'
        }
        $InvalidBuiltInProfileEntries = @(
            $DeclaredBuiltInProfileEntries | Where-Object {
                -not ([string]$_.path).StartsWith('profiles/built-in/', [StringComparison]::Ordinal) -or
                $_.role -ne 'builtInProfile'
            }
        )
        if ($InvalidBuiltInProfileEntries.Count -ne 0) {
            throw 'Release manifest built-in profile paths and roles are inconsistent.'
        }
        if ($ExpectedAdmissionSource -eq 'prebuilt') {
            Assert-PrebuiltCatalogManifestEntry -Entries @($manifest.files)
        }
        $PackageTrustIndexEntries = @(
            $DeclaredBuiltInProfileEntries | Where-Object {
                ([string]$_.path) -eq $PackageTrustIndexPackagePath
            }
        )
        if ($PackageTrustIndexEntries.Count -ne 1) {
            throw 'Release manifest must contain exactly one package trust index.'
        }
        $PackageTrustIndexPath = Join-Path $packageRoot $PackageTrustIndexPackagePath
        if ((Get-LowerSha256 -Path $PackageTrustIndexPath) -ne $ApprovedPackageTrustIndexSha256) {
            throw 'Release package trust index does not match the exact reviewed identity.'
        }
        $PackageTrustIndex = Get-Content -LiteralPath $PackageTrustIndexPath -Raw |
            ConvertFrom-Json -Depth 32
        if ([string]$PackageTrustIndex.schemaVersion -ne '1.5' -or
            [string]$PackageTrustIndex.trustAnchorBindingId -ne 'built-in-profile-bundle-v2') {
            throw 'Release package trust index has an unsupported schema or trust anchor.'
        }
        $BuiltInProfileBundleManifests = @(
            $DeclaredBuiltInProfileEntries | Where-Object {
                ([string]$_.path) -match '^profiles/built-in/[^/]+/profile-bundle\.json$'
            }
        )
        if ($BuiltInProfileBundleManifests.Count -eq 0) {
            throw 'Release manifest has no built-in profile bundle manifest.'
        }
        $IndexedManifestPaths = @(
            @($PackageTrustIndex.bundles) | ForEach-Object {
                "profiles/built-in/$([string]$_.bundleDirectory)/profile-bundle.json"
            } | Sort-Object
        )
        $DeclaredManifestPaths = @(
            $BuiltInProfileBundleManifests | ForEach-Object { [string]$_.path } | Sort-Object
        )
        if (Compare-Object -ReferenceObject $IndexedManifestPaths -DifferenceObject $DeclaredManifestPaths) {
            throw 'Release package trust index and bundle manifest inventory differ.'
        }
        foreach ($TrustEntry in @($PackageTrustIndex.bundles)) {
            $BundleDirectory = [string]$TrustEntry.bundleDirectory
            if ($BundleDirectory -notmatch '^[a-z0-9]+(?:-[a-z0-9]+)*$') {
                throw "Release package trust index has an unsafe bundle directory '$BundleDirectory'."
            }
            $BundleRoot = Join-Path $packageRoot "profiles/built-in/$BundleDirectory"
            $BundleManifestPath = Join-Path $BundleRoot 'profile-bundle.json'
            $BundleManifest = Get-Content -LiteralPath $BundleManifestPath -Raw | ConvertFrom-Json
            $BundleEntries = @($BundleManifest.entries)
            if ($BundleEntries.Count -eq 0 -or
                [string]$BundleManifest.schemaVersion -ne [string]$TrustEntry.bundleSchemaVersion -or
                [string]$BundleManifest.bundleVersion -ne [string]$TrustEntry.bundleVersion -or
                [string]$BundleManifest.contentHash -ne [string]$TrustEntry.contentHash -or
                [string]$BundleManifest.trustAnchorBindingId -ne [string]$PackageTrustIndex.trustAnchorBindingId -or
                [string]$BundleManifest.hashAlgorithm -ne 'sha256-rfc8785-entry-array-v1' -or
                (Get-ProfileBundleEntryArrayHash -Entries $BundleEntries) -ne [string]$BundleManifest.contentHash) {
                throw "Release built-in profile bundle '$BundleDirectory' differs from its trust-index identity."
            }
            foreach ($BundleEntry in $BundleEntries) {
                $EntryPath = [string]$BundleEntry.path
                Assert-SafeProfileBundlePath -RelativePath $EntryPath
                $EntryFile = Join-Path $BundleRoot $EntryPath.Replace('/', [IO.Path]::DirectorySeparatorChar)
                if (-not (Test-Path -LiteralPath $EntryFile -PathType Leaf) -or
                    [string]$BundleEntry.contentHash -notmatch '^[0-9a-f]{64}$' -or
                    (Get-LowerSha256 -Path $EntryFile) -ne [string]$BundleEntry.contentHash) {
                    throw "Release built-in profile bundle file hash differs: $BundleDirectory/$EntryPath"
                }
            }
        }
        if ($ExpectedAdmissionSource -eq 'prebuilt') {
            Assert-PackagedPrebuiltCatalog `
                -PackageRoot $packageRoot `
                -ApprovedTrustIndexSha256 $ApprovedPackageTrustIndexSha256
        }
        # Published pre-1.3.0 packages shipped both loose catalogs.
        $LegacyCatalogPaths = @(($RuntimeCatalogRoot + 'catalog.json'), $FlashMapPath)
        $DeclaredRuntimeCatalogPaths = @(
            $DeclaredBuiltInProfileEntries |
                Where-Object { ([string]$_.path).StartsWith($RuntimeCatalogRoot, [StringComparison]::Ordinal) } |
                ForEach-Object { [string]$_.path } |
                Sort-Object
        )
        if (Compare-Object -ReferenceObject $LegacyCatalogPaths -DifferenceObject $DeclaredRuntimeCatalogPaths) {
            throw 'Release manifest runtime catalog files differ from the approved allowlist.'
        }
    }
    $RequiresCanonicalGoldenReference = -not $IsManualOnlyManifest
    if ($RequiresCanonicalGoldenReference -and
        $ManifestVersion -match '^(\d+)\.(\d+)\.(\d+)') {
        $RequiresCanonicalGoldenReference =
            [int]$Matches[1] -gt 1 -or
            ([int]$Matches[1] -eq 1 -and [int]$Matches[2] -gt 0) -or
            ([int]$Matches[1] -eq 1 -and [int]$Matches[2] -eq 0 -and [int]$Matches[3] -ge 8)
    }
    if ($RequiresCanonicalGoldenReference) {
        Assert-CanonicalGoldenReference -PackageRoot $packageRoot -ReleaseManifest $manifest -ProductVersion $ProductVersion
    }

    foreach ($entry in $manifest.files) {
        Assert-FileHash -Root $packageRoot -Entry $entry
    }
    Assert-ReleaseSidecars -PackageRoot $packageRoot -PackageDirectory (Split-Path -Parent $fullPackagePath) `
        -Manifest $manifest -ProductVersion $ProductVersion

    $expectedPackagePaths = @(
        @($manifest.files | ForEach-Object { [string]$_.path }) +
        @('RELEASE-MANIFEST.json', 'SHA256SUMS.txt')
    ) | Sort-Object
    $actualPackagePaths = @(
        Get-ChildItem -LiteralPath $packageRoot -File -Recurse |
            ForEach-Object { Get-RelativePackagePath -Root $packageRoot -Path $_.FullName } |
            Sort-Object
    )
    if (Compare-Object -ReferenceObject $expectedPackagePaths -DifferenceObject $actualPackagePaths) {
        throw 'Release package files differ from the manifest closed allowlist.'
    }

    foreach ($line in Get-Content -LiteralPath (Join-Path $packageRoot 'SHA256SUMS.txt') -Encoding utf8) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        $parts = $line -split '  ', 2
        if ($parts.Count -ne 2) {
            throw "Invalid SHA256SUMS entry '$line'."
        }

        $path = Join-Path $packageRoot $parts[1]
        if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-LowerSha256 -Path $path) -ne $parts[0]) {
            throw "SHA256SUMS verification failed for '$($parts[1])'."
        }
    }

    . (Join-Path $PSScriptRoot 'ic_receipt_package.ps1')
    $receiptProvenancePath = Join-Path (Split-Path -Parent $fullPackagePath) ([string]$manifest.provenanceAsset)
    Assert-PackageIcReceipt -Manifest $manifest `
        -Provenance (Get-Content -LiteralPath $receiptProvenancePath -Raw | ConvertFrom-Json) `
        -ApplicationPath $applicationPath -StagingRoot $smokeRoot

    if ($null -ne $ExpectedAdmissionSource) {
        $ProbeOutputPath = Join-Path $smokeRoot 'profile-catalog-probe.stdout'
        $ProbeErrorPath = Join-Path $smokeRoot 'profile-catalog-probe.stderr'
        $ProbeProcess = Start-Process -FilePath $applicationPath `
            -ArgumentList '--profile-catalog-probe-v1' `
            -WorkingDirectory $packageRoot `
            -RedirectStandardOutput $ProbeOutputPath `
            -RedirectStandardError $ProbeErrorPath `
            -PassThru -NoNewWindow
        try {
            if (-not $ProbeProcess.WaitForExit(60000)) {
                throw 'Prebuilt catalog headless probe timed out.'
            }
            if ($ProbeProcess.ExitCode -ne 0) {
                throw "Prebuilt catalog headless probe failed with exit code $($ProbeProcess.ExitCode)."
            }
            $ProbeLines = @(Get-Content -LiteralPath $ProbeOutputPath -Encoding utf8)
            if ($ProbeLines.Count -ne 1) {
                throw 'Prebuilt catalog headless probe did not return exactly one JSON line.'
            }
            $Probe = $ProbeLines[0] | ConvertFrom-Json -ErrorAction Stop
            if ($Probe.schemaVersion -cne 'nfc-profile-catalog-probe-v1' -or
                $Probe.admissionSource -cne $ExpectedAdmissionSource -or
                $Probe.catalogLoaded -ne $true -or
                $null -ne $Probe.rejectionCode) {
                throw "Prebuilt catalog headless probe did not confirm admission-source=$ExpectedAdmissionSource."
            }
        }
        finally {
            if (-not $ProbeProcess.HasExited) {
                Stop-Process -Id $ProbeProcess.Id -Force
                $ProbeProcess.WaitForExit()
            }
            $ProbeProcess.Dispose()
        }
    }

    $workerPath = Join-Path $packageRoot 'external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe'
    $request = '{"protocolVersion":"1.0","requestId":"release-smoke","operation":"calculate","algorithmId":"crc-32-mpeg-2","payloadBase64":"MTIzNDU2Nzg5"}'
    $workerOutput = [string]::Join([Environment]::NewLine, @($request | & $workerPath))
    if ($LASTEXITCODE -ne 0) {
        throw 'Bundled CRC worker exited with a non-zero code.'
    }

    $workerResponse = $workerOutput | ConvertFrom-Json
    if ($workerResponse.result.valueHex -ne '0x0376E6E7') {
        throw "Bundled CRC worker returned '$($workerResponse.result.valueHex)', expected 0x0376E6E7."
    }

    if ($RequiresCombinerRuntime) {
        Invoke-CombinerSmoke -PackageRoot $packageRoot -SmokeRoot $smokeRoot
    }

    if (-not $SkipUiLaunch) {
        $application = $null
        try {
            $application = Start-Process `
                -FilePath (Join-Path $packageRoot 'NvtFwCombiner.exe') `
                -WorkingDirectory $packageRoot `
                -PassThru
            $startupDeadline = [DateTime]::UtcNow.AddSeconds($StartupWaitSeconds)
            do {
                Start-Sleep -Milliseconds 100
                $application.Refresh()
            }
            while (
                -not $application.HasExited -and
                $application.MainWindowHandle -eq 0 -and
                [DateTime]::UtcNow -lt $startupDeadline
            )

            if ($application.HasExited) {
                throw "Bundled application exited during startup with code $($application.ExitCode)."
            }
            if ($application.MainWindowHandle -eq 0) {
                throw "Bundled application did not create a main window within $StartupWaitSeconds seconds."
            }
            if (-not $application.Responding) {
                throw 'Bundled application main window is not responding.'
            }
        }
        finally {
            if ($null -ne $application) {
                $application.Refresh()
                if (-not $application.HasExited) {
                    Stop-Process -Id $application.Id -Force
                    $application.WaitForExit()
                }
                $application.Dispose()
            }
        }
    }

    Write-Host "Release smoke passed: $(Split-Path -Leaf $fullPackagePath)"
}
finally {
    if ($KeepExtracted) {
        Write-Host "Release smoke extraction retained: $smokeRoot"
    }
    elseif (Test-Path -LiteralPath $smokeRoot) {
        Remove-Item -LiteralPath $smokeRoot -Recurse -Force
    }
}
