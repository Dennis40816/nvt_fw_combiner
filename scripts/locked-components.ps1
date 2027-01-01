param(
    [Parameter(Mandatory = $true)][string[]]$Projects,
    [string]$PackageRoot,
    [string]$Python
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$Components = [Collections.Generic.SortedDictionary[string, object]]::new([StringComparer]::OrdinalIgnoreCase)

function Add-Component([string]$Name, [string]$Version, [string]$Source, $Assets) {
    if ([string]::IsNullOrWhiteSpace($Version)) { throw "Missing version for $Name in $Source." }
    $Key = "$Name/$Version"
    if ($Components.ContainsKey($Key)) { return }

    $License = 'NOASSERTION'
    if ($Assets) {
        foreach ($Folder in $Assets.packageFolders.Keys) {
            $Path = Join-Path $Folder "$Key/$Name.nuspec".ToLowerInvariant()
            if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { continue }
            $Nuspec = [xml](Get-Content -LiteralPath $Path -Raw)
            $Expression = $Nuspec.package.metadata.SelectSingleNode("*[local-name()='license' and @type='expression']")
            if ($Expression -and $Expression.InnerText.Trim()) { $License = $Expression.InnerText.Trim() }
            break
        }
    }
    $Components[$Key] = [ordered]@{
        name = $Name
        versionInfo = $Version
        SPDXID = "SPDXRef-Dependency-$Name-$Version"
        sourceInfo = $Source
        filesAnalyzed = $false
        downloadLocation = 'NOASSERTION'
        licenseDeclared = $License
        licenseConcluded = 'NOASSERTION'
        copyrightText = 'NOASSERTION'
    }
}

foreach ($Project in $Projects) {
    $Directory = Split-Path -Parent $Project
    $Lock = Get-Content -LiteralPath (Join-Path $Directory 'packages.lock.json') -Raw | ConvertFrom-Json -AsHashtable
    $AssetsPath = Join-Path $Directory 'obj/project.assets.json'
    if (-not (Test-Path -LiteralPath $AssetsPath -PathType Leaf)) {
        throw "Missing restored project.assets.json for $Project."
    }
    $Assets = Get-Content -LiteralPath $AssetsPath -Raw | ConvertFrom-Json -AsHashtable
    $Windows = $Assets.targets['net10.0/win-x64']
    if (-not $Windows) { throw "Missing net10.0/win-x64 target in $AssetsPath." }
    foreach ($Target in $Lock.dependencies.Values) {
        foreach ($Pin in $Target.GetEnumerator()) {
            if ($Pin.Value.type -eq 'Project') { continue }
            $Key = "$($Pin.Key)/$($Pin.Value.resolved)"
            $Node = $Windows[$Key]
            if (-not $Node -or $Node['type'] -ne 'package') {
                throw "Cannot classify locked package $Key for win-x64 in $AssetsPath."
            }
            foreach ($Kind in 'runtime', 'native', 'resource') {
                if ($Node[$Kind] -and ($Node[$Kind].Keys -notmatch '(^|/)_\._$')) {
                    Add-Component $Pin.Key $Pin.Value.resolved 'NuGet win-x64' $Assets
                    break
                }
            }
        }
    }

    # Restore also downloads runtime packs for frameworks the project does not reference.
    $Framework = $Assets.project.frameworks['net10.0']
    if (-not $Framework['frameworkReferences'] -or $Framework.frameworkReferences.Count -eq 0) {
        throw "Missing runtime pack references for $Project."
    }
    foreach ($Reference in $Framework.frameworkReferences.Keys) {
        $Pack = @($Framework['downloadDependencies'] | Where-Object { $_ -and $_.name -eq "$Reference.Runtime.win-x64" })
        if ($Pack.Count -ne 1 -or $Pack[0].version -notmatch '^\[([^,\s\]]+),\s*\1\]$') {
            throw "Cannot identify the exact $Reference runtime pack for win-x64 in $Project."
        }
        Add-Component $Pack[0].name $Matches[1] '.NET runtime pack' $Assets
    }
}

if ($PackageRoot) {
    $Versions = @(& $Python -c 'import platform, PyInstaller; print(platform.python_version()); print(PyInstaller.__version__)')
    if ($LASTEXITCODE -ne 0 -or $Versions.Count -ne 2) { throw 'Cannot identify CRC worker build versions.' }
    Add-Component 'Python' $Versions[0] 'CRC worker interpreter'
    Add-Component 'PyInstaller' $Versions[1] 'CRC worker build'

    $Catalog = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../external-tools/catalog.json') -Raw | ConvertFrom-Json
    foreach ($Tool in $Catalog.tools | Where-Object releaseStatus -eq 'included') {
        if ($Tool.artifactOrigin -eq 'generated') {
            Add-Component $Tool.logicalId $Tool.version $Tool.packagePath
        }
        else {
            $Manifest = Get-Content -LiteralPath (Join-Path $PackageRoot $Tool.manifestPath) -Raw | ConvertFrom-Json
            Add-Component $Manifest.toolId $Manifest.toolVersion $Tool.executablePath
        }
    }
    foreach ($Path in $Catalog.releasePackagePaths -like '*.dll') {
        $Dll = Get-Item -LiteralPath (Join-Path $PackageRoot $Path)
        Add-Component $Dll.Name $Dll.VersionInfo.FileVersion $Path
    }
}

$Components.Values
