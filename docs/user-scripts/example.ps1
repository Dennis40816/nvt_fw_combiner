# Copyright (c) 2026. All rights reserved.
param([Parameter(Mandatory = $true)][string]$RequestPath)

$ErrorActionPreference = 'Stop'
$request = Get-Content -LiteralPath $RequestPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($request.protocolVersion -ne 1) { throw 'Unsupported NFC user-script protocol.' }
$demo = @($request.regions | Where-Object { $_.name -ceq 'demo' })
if ($demo.Count -ne 1 -or $demo[0].access -cne 'write' -or $demo[0].addressSpace -cne 'work') {
  throw 'This example requires one writable work region named demo.'
}
[byte[]]$bytes = [System.IO.File]::ReadAllBytes((Join-Path $PWD 'work.bin'))
if ($demo[0].start -lt 0 -or $demo[0].end -le $demo[0].start -or $demo[0].end -gt $bytes.Length) {
  throw 'The demo range is outside work.bin.'
}
$bytes[[int]$demo[0].start] = 0x42
[System.IO.File]::WriteAllBytes((Join-Path $PWD 'work.bin'), $bytes)
$result = @{ warnings = @(); notes = @('The synthetic demo byte was written.') }
$json = $result | ConvertTo-Json -Depth 8
$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText((Join-Path $PWD 'result.json'), $json, $utf8)
exit 0
