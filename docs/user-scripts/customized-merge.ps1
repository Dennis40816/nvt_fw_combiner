# Copyright (c) 2026. All rights reserved.
# Customized Merge global example: read an input by mapping name, edit the built image.
param([Parameter(Mandatory = $true)][string]$RequestPath)

$ErrorActionPreference = 'Stop'
$request = Get-Content -LiteralPath $RequestPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($request.protocolVersion -ne 1) { throw 'Unsupported NFC user-script protocol.' }

# The first mapping row of a fresh Customized Merge window is 'customized-merge-map-1'.
# The name is exact and case-sensitive, so compare with -ceq.
$artifact = @($request.inputs | Where-Object { $_.slot -ceq 'customized-merge-map-1' })
if ($artifact.Count -ne 1) { throw 'Unknown input binding: customized-merge-map-1' }

[byte[]]$original = [System.IO.File]::ReadAllBytes((Join-Path $PWD $artifact[0].path))
[byte[]]$built = [System.IO.File]::ReadAllBytes((Join-Path $PWD 'work.bin'))
if ($original.Length -lt 2 -or $built.Length -lt 4) {
  throw 'This example needs an input of at least 2 bytes and an output of at least 4 bytes.'
}
$built[2] = $built[2] -bxor $original[0]
$built[3] = $built[3] -bxor $original[1]
[System.IO.File]::WriteAllBytes((Join-Path $PWD 'work.bin'), $built)
exit 0
