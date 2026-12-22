# Copyright (c) 2026 MSP/FW3. All rights reserved.
# Shared by the protected packager and standalone package smoke. No firmware semantics.

function Assert-IcReceiptDigest {
    param(
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$ExpectedDigest,
        [Parameter(Mandatory = $true)][AllowEmptyString()][string]$ActualDigest
    )
    if ($ExpectedDigest -cnotmatch '^[0-9a-f]{64}$' -or
        $ActualDigest -cnotmatch '^[0-9a-f]{64}$' -or $ExpectedDigest -cne $ActualDigest) {
        throw 'Embedded IC receipt digest differs from the reviewed source or release provenance.'
    }
}

function Get-ReviewedIcReceiptDigest {
    param(
        [Parameter(Mandatory = $true)][string]$RepositoryRoot,
        [Parameter(Mandatory = $true)][string]$Python,
        [Parameter(Mandatory = $true)][string]$StagingRoot
    )
    $Generator = Join-Path $RepositoryRoot 'eng/ic-tree/build_receipt.py'
    $TreeRoot = Join-Path $RepositoryRoot 'profiles/ic-files'
    $ReceiptPath = Join-Path $StagingRoot 'reviewed-ic-receipt.json'
    $LoaderPath = Join-Path $StagingRoot 'reviewed-ic-loader-version.g.cs'
    & $Python -B $Generator --root $TreeRoot --output $ReceiptPath --loader-version-output $LoaderPath
    if ($LASTEXITCODE -ne 0) { throw 'Reviewed IC receipt generation failed.' }
    & $Python -B $Generator --root $TreeRoot --output $ReceiptPath --loader-version-output $LoaderPath --check
    if ($LASTEXITCODE -ne 0) { throw 'Independent IC receipt regeneration comparison failed.' }
    return (Get-FileHash -LiteralPath $ReceiptPath -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Get-EmbeddedIcReceiptDigest {
    param(
        [Parameter(Mandatory = $true)][string]$ApplicationPath,
        [Parameter(Mandatory = $true)][string]$StagingRoot
    )
    $OutputPath = Join-Path $StagingRoot 'ic-receipt-probe.stdout'
    $ErrorPath = Join-Path $StagingRoot 'ic-receipt-probe.stderr'
    $ProbeProcess = Start-Process -FilePath $ApplicationPath `
        -ArgumentList '--embedded-ic-receipt-probe-v1' `
        -WorkingDirectory (Split-Path -Parent $ApplicationPath) `
        -RedirectStandardOutput $OutputPath -RedirectStandardError $ErrorPath `
        -PassThru -WindowStyle Hidden
    try {
        if (-not $ProbeProcess.WaitForExit(30000)) {
            throw 'Embedded IC receipt headless probe timed out.'
        }
        if ($ProbeProcess.ExitCode -ne 0 -or (Get-Item -LiteralPath $OutputPath).Length -gt 8192) {
            throw 'Embedded IC receipt headless probe failed.'
        }
        $Lines = @(Get-Content -LiteralPath $OutputPath -Encoding utf8)
        if ($Lines.Count -ne 1) { throw 'Embedded IC receipt probe must return exactly one JSON line.' }
        $Probe = $Lines[0] | ConvertFrom-Json -ErrorAction Stop
        $Names = @($Probe.PSObject.Properties.Name | Sort-Object)
        $ExpectedNames = @('fileCount', 'loaderSemanticVersion', 'receiptSha256', 'refusalCode', 'schemaVersion')
        if (($Names -join ',') -cne ($ExpectedNames -join ',') -or
            $Probe.schemaVersion -cne 'nfc-ic-receipt-v1' -or $null -ne $Probe.refusalCode -or
            ($Probe.fileCount -isnot [long] -and $Probe.fileCount -isnot [int])) {
            throw 'Embedded IC receipt probe returned an invalid response.'
        }
        if ($Probe.fileCount -le 0 -or
            $Probe.loaderSemanticVersion -isnot [string] -or $Probe.receiptSha256 -isnot [string] -or
            [string]::IsNullOrWhiteSpace($Probe.loaderSemanticVersion) -or
            [string]$Probe.receiptSha256 -cnotmatch '^[0-9a-f]{64}$') {
            throw 'Embedded IC receipt probe did not admit a nonempty tree.'
        }
        return [string]$Probe.receiptSha256
    }
    finally {
        if (-not $ProbeProcess.HasExited) {
            $ProbeProcess.Kill($true)
            $ProbeProcess.WaitForExit()
        }
        $ProbeProcess.Dispose()
    }
}

function Assert-PackageIcReceipt {
    param(
        [Parameter(Mandatory = $true)][object]$Manifest,
        [Parameter(Mandatory = $true)][object]$Provenance,
        [Parameter(Mandatory = $true)][string]$ApplicationPath,
        [Parameter(Mandatory = $true)][string]$StagingRoot
    )
    $Property = $Provenance.PSObject.Properties['embeddedIcReceiptSha256']
    if ($null -eq $Property) {
        $ProductVersion = [version](([string]$Manifest.version -split '[-+]', 2)[0])
        if ($ProductVersion -ge [version]'1.3.0') {
            throw 'Release provenance is missing the embedded IC receipt digest.'
        }
        return
    }
    if ($Property.Value -isnot [string] -or $Property.Value -cnotmatch '^[0-9a-f]{64}$') {
        throw 'Release provenance has a malformed embedded IC receipt digest.'
    }
    $ActualDigest = Get-EmbeddedIcReceiptDigest -ApplicationPath $ApplicationPath -StagingRoot $StagingRoot
    Assert-IcReceiptDigest -ExpectedDigest ([string]$Property.Value) -ActualDigest $ActualDigest
}
