# NVT FW Combiner

Windows portable packages from 1.1.8 also include Combiner's app-local Microsoft
VC++ runtime; no system-wide VC++ Runtime installation is required. See
[third-party notices](THIRD_PARTY_NOTICES.md#microsoft-visual-c-runtime).

NVT FW Combiner is a profile-driven desktop utility for deterministic firmware image composition. The repository begins at the architecture/bootstrap node `v0.1.0-dev.0`; it does **not** claim firmware parity yet.

## Product model

All workflows compile to one checked `CompositionEngine`:

- **Merge** initializes a blank image and synthesizes a new output.
- **Replace** clones one required reference BIN and modifies the clone.
- **Customized Merge** compiles explicit source-to-target mappings into checked copy operations.
  Open it from Home or select **Customized** under Merge → Mode.
  Use `nvt_fw_combiner workflows list --workflow customized-merge` to list eligible ICs.
  For example, `nvt_fw_combiner customized-merge preview --profile NT51929 --size 0x100 --mapping 0x0+0x0+0x20=source.bin`
  previews a 32-byte copy into a 256-byte blank image. Use `build` in place of `preview` to write the image.
  A CLI build needs `--allow-global-scripts` only if a global script will run.
  If you skip every configured global script with `--skip-global-script`, you
  need no consent flag. If required consent is missing, the CLI lists the names
  and hashes of the scripts you did not skip. It publishes nothing. Scripts
  that change the output length additionally require `--allow-script-length-change`;
  otherwise both lengths are reported and nothing is published. Consent is never
  stored. See the [script protocol](docs/user-scripts/README.md).

The three Merge workflows are **Standard Merge**, **AB Merge**, and **Customized Merge**.
**DP/CtrlRAM Replace** permits only named physical TP CtrlRAM regions and approved groups of those regions.

The canonical specification is [`SPEC.md`](SPEC.md). The access matrix is documented in [`docs/architecture/experience-and-access-policy.md`](docs/architecture/experience-and-access-policy.md).

## Update a flash image in two manual steps (1.3.0)

Use the same IC for both steps:

1. Open **CtrlRAM Replace**, select the existing TP BIN as **Base firmware**,
   and place the replacement CtrlRAM BINs in their matching slots. Click
   **Build** to produce the new TP BIN.
2. Open **Standard Merge**. Select the new TP BIN from step 1 in **TP BIN**
   and the DP (Initial Code) file in **DP BIN**. Click **Build** to produce
   the flash image.

For **NT51951**, select the LDC file again in **LDC BIN** during step 2.
Without this selection, the LDC data from the old image is not carried into
the new flash image.

## Bootstrap

Initialize one fixed local test area once. Replace the example path only when
the machine uses another existing absolute directory outside the repository:

```powershell
$testArea = 'D:\NvtFwCombiner-TestArea'
New-Item -ItemType Directory -Force $testArea, (Join-Path $testArea 'temp')
[Environment]::SetEnvironmentVariable('NFC_TEST_AREA_ROOT', $testArea, 'User')
```

Windows PowerShell:

```powershell
$env:NFC_TEST_AREA_ROOT = [Environment]::GetEnvironmentVariable('NFC_TEST_AREA_ROOT', 'User')
$env:TEMP = Join-Path $env:NFC_TEST_AREA_ROOT 'temp'
$env:TMP = $env:TEMP
$env:TMPDIR = $env:TEMP
./scripts/install-dotnet.ps1 -Scope Repository
$env:DOTNET_ROOT = "$PWD/.dotnet"
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
dotnet --version
python -m pip install -e "./tools/crc-worker[dev]"
python ./scripts/verify.py --all
```

Linux/macOS shell:

```bash
export NFC_TEST_AREA_ROOT=/absolute/fixed/NvtFwCombiner-TestArea
export TEMP="$NFC_TEST_AREA_ROOT/temp"
export TMP="$TEMP"
export TMPDIR="$TEMP"
mkdir -p "$TEMP"
./scripts/install-dotnet.sh --scope repository
export DOTNET_ROOT="$PWD/.dotnet"
export PATH="$DOTNET_ROOT:$DOTNET_ROOT/tools:$PATH"
dotnet --version
python -m pip install -e './tools/crc-worker[dev]'
python scripts/verify.py --all
```

The installers read the exact stable .NET 10 SDK from [`global.json`](global.json), install it under `.dotnet/` by default, verify the installation, and do not require administrator rights.
Every later verifier or direct narrow-test shell repeats the four environment
exports above. GitHub Actions does not use the local declaration; the canonical
verifier derives `RUNNER_TEMP/NvtFwCombiner-TestArea` itself.

## Open CtrlRAM inputs in the desktop UI

The `1.1.4` development UI can open DP/CtrlRAM Replace and inspect explicitly
selected files from a command prompt. This loads the existing screen only:
it does **not** execute Preview, Build, CRC processing, or write an output BIN.
The IC and IC Number must be available in the current catalog. For example:

```cmd
NvtFwCombiner.Desktop.exe --workflow ctrlram-replace --ic NT51950 --ic-num single --base "C:\Firmware\Base.bin" --ctrlram "replace-ctrlram-nf=C:\Firmware\nf.bin"
```

Use the actual executable/file paths on your machine. Repeat `--ctrlram` for
additional distinct slot IDs, such as `replace-ctrlram-normal` or
`replace-ctrlram-vn` when the inspected Base offers those slots. Quote each
complete `slot-id=path` argument when paths contain spaces. Relative file paths
resolve from the process working directory; `--option=value` is also accepted.

All five options shown above are required; `--page replace` is optional.
Malformed/duplicate arguments, unknown options, another page or report-loading
options reject input startup. Unsupported IC/Number/slot IDs report the available
choices instead of falling back. File errors use the normal slot diagnostics;
IC/Number mismatch prompts still require the user's decision and stop further
automatic selections. Already loaded inputs remain visible for review or manual
correction. No files are read until the canonical catalog is ready, and ordinary
interactive startup is unchanged when these input options are absent.

Capture currently supports only an opened saved run report and closes when finished:

```cmd
start /wait "" NvtFwCombiner.Desktop.exe --report run.json --open-report --capture report.png 2>capture-errors.txt
echo %ERRORLEVEL%
type capture-errors.txt
```

Desktop is a WinExe; wait for the process and redirect stderr to collect diagnostics.
`--help` alone prints usage and exits `0`; redirect stdout to a file to read it from cmd.
Use a new `.png` in an existing parent folder given by its real path;
add `--overwrite-capture` for atomic replacement, subject to [SPEC.md](SPEC.md)'s protected-path rules.
Capture exits: `0` committed PNG; `1` expected load/draw/save failure; `64` refused request;
`70` unexpected exception, cancellation or the 300-second capture deadline.
Strict UI parsing and these capture/help exit codes apply only when `--capture` or `--help` is present.

## Deploy a published version to an update source

Use one Windows command after the exact stable GitHub Release exists. The
source root and its `packages` child must already exist as ordinary local-drive
or UNC directories. Copy `CatalogPublishedAtUtc` from the protected release
workflow evidence or its single-version handoff; GitHub's `publishedAt` is not
the canonical Catalog value.

First validate the stable Release, download, digest, destination path, and
existing package without changing the source:

```powershell
.\scripts\deploy-update-source.ps1 `
  -Version '1.0.8' `
  -CatalogPublishedAtUtc '2026-09-01T00:00:00Z' `
  -SourceRoot 'G:\AUTO\projects\模組專案開發\NVT_FW_Combiner' `
  -WhatIf
```

Replace the timestamp with the exact release evidence, review the plan, and
run the same command without `-WhatIf`. The script is pinned to
`Dennis40816/nvt_fw_combiner`. It authenticates with `gh`, accepts only the
exact non-draft, non-prerelease `v<Version>` Release and canonical Windows ZIP,
verifies the published size and SHA-256 after downloading, preserves every
existing version package, admits a new ZIP without overwrite, and calls the
existing locked `create_update_catalog.py` publisher. The exact GitHub Release
body becomes that version's Catalog release notes, so the same command remains
valid for 1.0.9 and later changelogs. It does not publish tags, Releases, or the
live Registry.

Catalog v1 is the default and is the required 1.0.7-to-1.0.8 canary path. After
the v1 canary, Catalog v2 can assign `manual-only` or `notify`; provide one
explicit assignment for every retained version because the tool never guesses:

```powershell
.\scripts\deploy-update-source.ps1 `
  -Version '1.0.8' `
  -CatalogPublishedAtUtc '2026-09-01T00:00:00Z' `
  -SourceRoot 'G:\AUTO\projects\模組專案開發\NVT_FW_Combiner' `
  -CatalogSchemaVersion 2 `
  -NotificationPolicy @('1.0.7=notify', '1.0.8=manual-only')
```

If Catalog publication fails after a new immutable ZIP was admitted, retain
and report the unreferenced ZIP. Do not delete it manually until a
repository-owned Catalog-publisher operation proves under its existing lock
that neither Catalog version references its path, version, or bytes.

The Registry is a separate R3 route decision. After Version **Self-test**
confirms all retained versions and the new install, use the ACL-preserving,
complete-route workflow in
[`docs/contracts/update-source-registry-v1.md`](docs/contracts/update-source-registry-v1.md).
Lower-level package, handoff, and validation evidence remains in
[`docs/ci/release-package.md`](docs/ci/release-package.md).

## Documentation start point

Start documentation work here. This is navigation, not a second TODO list;
each linked canonical source owns its scoped facts.

| Need | Canonical route |
| --- | --- |
| Current TODO and version allocation | [NFC roadmap](docs/architecture/nfc_roadmap.md) — linked handoffs provide detail; its owner-unallocated queue is not approved work. |
| Repository document convergence | [v1.1.2 handoff](docs/architecture/v1.1.2-repository-document-convergence-handoff.md) and [manifest](docs/architecture/v1.1.2-repository-document-convergence-manifest.md) — Phase 1 frozen evidence and the current Phase 2 basis; no second inventory or TODO owner. |
| Product and behavior | [SPEC.md](SPEC.md) |
| Architecture decisions | [ADR index](docs/adr/README.md) |
| Development and agent workflow | [AGENTS.md](AGENTS.md), [development execution workflow](docs/governance/development-execution-workflow.md), [branch/version/release governance](docs/governance/branch-version-and-release-governance.md), [agent-skill routing](docs/governance/agent-skill-routing.md), and generated [agent-skill inventory](docs/governance/agent-skill-inventory.md) |
| Release history and evidence | [CHANGELOG.md](CHANGELOG.md), [verification report](docs/references/verification-report.md), and [release package](docs/ci/release-package.md) |

## Reference and license boundary

New repository code is MIT licensed. `refcode/` remains reference evidence subject to its source ownership and is excluded from production projects and release packages. See [`docs/governance/license-scope.md`](docs/governance/license-scope.md).
