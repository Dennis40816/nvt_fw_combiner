# Contributing

This repository uses protected `main`, a minor-line trunk, release branches
and short-lived feature branches under the canonical branch policy below.

## Branch model

Follow [Branch, Version, and Release Governance](docs/governance/branch-version-and-release-governance.md)
for branch targets, release freeze, merge-back, review resolution and recovery.

## Change sequence

Ordinary non-normative, non-classifier-governed prose uses the root `AGENTS.md`
R0 short path: preserve existing edits, update the existing document, review the
diff and affected links, and report the result. Run structure/consumer checks
when layout or parsed inputs change. No new issue, branch, ADR, code-size report
or product test is required for that path. AGENTS/governance and other
classifier-governed documents retain the review/integration obligations of
the [authority policy](docs/governance/authority-policy.json). Its path floors
and roles govern classification; normative, permission and release changes
retain their affected gates.

For R1-R3 implementation:

1. Use the owner-approved task or issue and its acceptance criteria; do not create a duplicate issue solely for ceremony.
2. Use the appropriate branch under branch governance and complete the [admission fields](.github/pull_request_template.md), including owner search and the single writer's owned paths.
3. Read root and applicable nested `AGENTS.md`; update an ADR when an architectural decision changes.
4. Implement a coherent change and run the relevant behavioral tests. Reuse an existing regression when it covers the change. Before each push, run `python scripts/verify.py --pre-push`: it runs the structure lane first and stops if that fails (the CI failures on #936 and #948 were confidential-path findings this lane reports in seconds), then builds the solution and runs the Bootstrap inventory and exact-count tests. Add `--bootstrap-shards` to also run every CI Bootstrap shard locally, `--jobs` at a time. Neither replaces CI or `--all`.
5. At an authorized, tested checkpoint, review the exact staged files and create a Conventional Commit. Do not stage unrelated work or require a commit per paragraph/test correction.
6. Run `python scripts/verify.py --all` once on the frozen R1-R3 integration/release candidate; root risk rules control interim local checks. A [tier B pull request](docs/governance/development-execution-workflow.md#tier-b-pull-requests) uses CI as this full run.
7. Open the pull request to the target set by branch governance, with the exact-head review and each required role's approval. Use a Conventional Commit style title.

## Current test-platform scope

See [Test architecture and retained v1.1.3 measurements](tests/README.md) for
project responsibilities, local/CI/release dependency diagrams, execution counts
and timing evidence. The diagrams document the existing verifier; they do not
introduce a second test entry point or change required gates.

Current release validation targets Windows x64; CI and release jobs run on
Windows. Six Unix-runtime-only integration tests were retired in v1.1.3 by
owner decision: two FIFO/socket cases and four process-group cleanup cases.
Their source remains recoverable in Git history. Windows execution now admits
zero skipped .NET cases. Shared tests that run on Windows, including mocked
platform-boundary checks, remain; production Unix compatibility code is unchanged.
This deletion was checked statically without a separate test rerun, as requested.
It does not waive final release verification or complete certified Golden output
execution. A possible future Linux CLI requires a separate support decision and
appropriate real-platform evidence; no version or date is committed here.

`NFC_TESTDATA_ROOT` points to the `nfc/` directory in the private `nvt-testdata`
repository, which mirrors this repository's `testdata/` tree. When unset, tests
and migrated scripts use the repository copy for now. A set value must name a
fully qualified, existing directory; an empty, relative or missing directory
fails instead of falling back.

CI also runs against the nvt-testdata commit pinned in
`testdata/nvt-testdata.json`. The `testdata-mirror` job checks out that commit
with the `TESTDATA_DEPLOY_KEY` secret and sets `NFC_TESTDATA_ROOT`. It requires
the same files with the same SHA-256 as the repository copy, then runs the .NET
test shards against it. The existing jobs keep testing the repository copy. A
run without the key fails, and fork or dependabot pull requests are reported as
unverified. Bump the pin in the same change that updates the mirror.
`scripts/testdata_mirror_check.py` owns the documented `FOREIGN_MIRROR_ENTRIES` exceptions, including exactly three private NT51929 footer-case firmware files pending public approval; only those mirror paths are skipped, their repository names remain reserved, and each declaration must be removed when its file is approved and added to the repository copy.

## Changing repository test data

A pull request that changes a file below `testdata/` must also change
`testdata/nvt-testdata.json`. Otherwise the `scope / changed paths` check fails
the pull request. A change to the pin file alone passes, and so does a file
copied from `testdata/` to another place. Do these steps in the same pull request:

1. In `nvt-testdata`, create a branch from the commit that the pin names.
2. Copy each added or changed file to the same relative path below `nfc/`.
   Delete each file that the pull request deletes.
3. Push the branch and open an `nvt-testdata` pull request.
4. Set `commit` in `testdata/nvt-testdata.json` to the new `nvt-testdata` commit.
5. Set `NFC_TESTDATA_ROOT` to the `nfc/` folder of that commit and run
   `python scripts/testdata_mirror_check.py`. It must report no difference.
   The check hashes every file below `testdata/`, untracked and ignored files
   too, so run it in a checkout that has no such files there.

Do not delete an `nvt-testdata` branch while a pin names one of its commits.

## Fixed test area

Run `python -B scripts/fetch_core_packages.py` before a manual `dotnet restore`.

To share one NuGet package cache across worktrees, set `NUGET_PACKAGES` to an
absolute directory in the developer or host environment before restoring and
verifying. For example, PowerShell can use
`$env:NUGET_PACKAGES = Join-Path $env:LOCALAPPDATA 'NuGet/shared-packages'`.
Unset it to keep the repository's `.packages` default; CI needs no change.
Restore remains locked (`dotnet restore NvtFwCombiner.slnx --locked-mode`).
The predecessor comparator deliberately removes this override from child
processes: its contract requires a fresh `.packages` restore in each worktree.
On older branches, NuGet still honors the variable, but verification tools
that assume repository-local `.packages` may fail; unset it on those branches
or apply the shared-cache tooling change before verifying. Older predecessor
comparators also inherit the override, so unset it before running them.

Create one absolute test root outside the repository once and persist it as the
user-level `NFC_TEST_AREA_ROOT`. On Windows the canonical local root is
`D:\NvtFwCombiner-TestArea` when that drive is available:

```powershell
$testArea = 'D:\NvtFwCombiner-TestArea'
New-Item -ItemType Directory -Force $testArea, (Join-Path $testArea 'temp')
[Environment]::SetEnvironmentVariable('NFC_TEST_AREA_ROOT', $testArea, 'User')
```

Every new PowerShell process explicitly loads the declaration and pins all
ambient temporary paths before a verifier or direct narrow test:

```powershell
$env:NFC_TEST_AREA_ROOT = [Environment]::GetEnvironmentVariable('NFC_TEST_AREA_ROOT', 'User')
$env:TEMP = Join-Path $env:NFC_TEST_AREA_ROOT 'temp'
$env:TMP = $env:TEMP
$env:TMPDIR = $env:TEMP
python scripts/verify.py --structure-only
```

Use the same preamble for `python scripts/verify.py --all`, `dotnet test`,
`python -m unittest`, and `python -m pytest`; a direct narrow test never selects
an arbitrary temporary directory. GitHub Actions supplies only `RUNNER_TEMP`;
the verifier derives its exact test root and rejects a conflicting declaration.

## Derived-file preflight

After an authorized source change, use the common tool to inspect and synchronize
its mechanical projections before formal verification. Keep the fixed test-area
preamble above when running tests or the verifier.

```text
python scripts/sync_derived.py --list
python scripts/sync_derived.py
python scripts/sync_derived.py --write --only v0916-workflow-contract --only ci-template-mirror
python scripts/sync_derived.py
python scripts/verify.py --all
```

After updating a checkout that was built before #1431, delete the old generated IC
files once, before running `python scripts/verify.py --all`:

```powershell
Get-ChildItem src/NvtFwCombiner.Infrastructure/obj, tests/*/bin, tests/*/obj -Recurse -Directory -Filter ic-tree-files | Remove-Item -Recurse -Force
```

The first check reports drift with a nonzero exit and a diff. Select only providers
whose source changes are within the current authorization; the example selects a
workflow/CI edit. Agents should perform that mechanical step autonomously, review
the resulting diff, then require the all-provider check to pass. A second write
must make no changes. Bare `--write` and every CI write are rejected.

| Provider | Source and generated targets |
| --- | --- |
| `v0916-workflow-contract` | Approved release workflow → four derived semantic digests, raw contract identity, existing plan/schema/test projections. |
| `ci-template-mirror` | Executable CI → exact bytes of `docs/ci/workflow-templates/ci.yml`; do not edit the mirror directly. |
| `reviewed-source-pins` | Approved canonical capability policy, package trust index and Golden release allowlist → named loader/package/smoke pins and the active test fixture. |
| `release-version-headers` | Authorized stable `VERSION` → only the numeric version headers in `SPEC.md` and `docs/references/verification-report.md`. |

Use `--write --only reviewed-source-pins` only after all changed source payloads
in that provider have been authorized; selecting it does not approve those
payloads. The Golden allowlist projection changes only its two existing package/smoke
raw-SHA pins, never its approval, version, date or payload declarations.
After an authorized version bump, use
`--write --only release-version-headers`; it preserves status prose, dates and
historical results and does not approve Golden redistribution for a new version.
Golden expectations, historical evidence/attestations, commit authority,
SDK versions and coverage baselines remain untouched. The release summary
template is not the CI mirror and is not overwritten.

Release manifest/SHA256SUMS/SBOM/provenance already come from `package.ps1`;
Catalog and Registry metadata from `create_update_catalog.py`; lab and intake
metadata from their existing generators. They need artifact or owner inputs and
are not duplicated in repository preflight. The canonical structure gate begins
with a read-only all-provider check; it never fixes its own expected values.
The boundary is recorded in [ADR 0068](docs/adr/0068-derived-file-synchronization.md).

## Pull request evidence

Use the [pull request template](.github/pull_request_template.md) and the
[execution workflow](docs/governance/development-execution-workflow.md) for
admission, verification evidence, independent exact-head review, role approvals
and waivers. Include the exact test commands/results, affected or unaffected
Golden hashes, compatibility and release impact, and remaining risks.

Firmware-semantic changes require human byte-level review. Generated output screenshots are not a substitute for golden regression.
