# Launcher slice 7: repository adoption

State: local, partial adoption under the explicit stop condition; no commit, push, GitHub mutation, build or test authorized.
Base: `f019dbf73465480750f1ce4f4033a531532b0464` (`origin/1.3.0` at dispatch).
Branch: `feature/1.3.0/launcher-s7-repositories`.
Implementation owner: Codex / GPT-6, primary runtime, single writer.
Risk: R2, Infrastructure adapter ownership under ADRs 0083, 0051, 0053 and 0062.

## Admission

- Outcome: delegate behavior-compatible repositories to the pinned Core 0.9.13 package; preserve NFC ports, strict manifest policy, admission wire format, limits and product identity.
- Non-goals: first-install materialization, filesystem recovery (including its admission-file call), package versions, Application/Contracts dependencies, UI, firmware bytes, publication.
- Mutable surfaces: the installed-launcher Infrastructure adapter, existing Core experience translation/dependency boundary, its Infrastructure tests, decreasing concept-owner baseline entries, and this local evidence/bug record.
- Existing owners: NFC `FileSystemInstalledLauncherRepository` supplies `IInstalledLauncherRepository` to Bootstrap, managed Launcher and recovery; Core `Launcher.Repository.FileSystemInstalledLauncherRepository` owns the extracted mechanism. NFC `ManagedPackageVerifier.TryReadCanonicalManifest`, `VersionManagementJsonContext` and `ManagedVersionAdmissionFileDocument` retain product admission and wire types.
- Disposition: `reuse` Core installed-launcher repository and existing `CoreExperienceTranslation` / `CoreExperienceDependencies`; `reject-duplicate` filesystem verification, topology and custody logic in the NFC installed-launcher adapter.
- Searched: `git --no-pager grep -n -E 'FileSystemManagedVersionRepository|FileSystemInstalledLauncherRepository|BoundedArchiveReader|ManagedPackageVerifier' -- src tests/NvtFwCombiner.Architecture.Tests`; `git --no-pager grep -n -E 'Core.*Lease|ToNfc\(.*ManagedLauncher|ToCore\(.*ManagedLauncher|class .*Lease|InstalledLauncherResult|IProductPackagePolicy|IManagedVersionAdmissionCodec' -- src/NvtFwCombiner.VersionManagement.Infrastructure`; `git --no-pager grep -n -E 'ManagedVersionAdmissionFileDocument|CoreExperienceTranslation|CoreExperienceDependencies|TryReadCanonicalManifest' -- src/NvtFwCombiner.VersionManagement.Infrastructure`. Reused the existing translation/dependency files and manifest parser rather than adding another boundary.
- Narrow gate: Infrastructure, Bootstrap and Architecture test projects, plus the caller-requested Application tests, Release configuration.
- Final gate: caller runs `python scripts/verify.py --pre-push` and the four requested Release test projects through its heavy-work queue/slot and configured test area. No execution is claimed here.
- Independent exact-head review: pending caller; this patch remains uncommitted. At most two local static review rounds.

## Managed repository stop condition

Ordinary installation is blocked by a real failure-output difference: NFC `FileSystemManagedVersionRepository.Installation.cs:96` returns `PromotionFailed` without a failure detail when managed-root acquisition fails; Core `Repository/FileSystemManagedVersionRepository.Installation.cs:24` adds `managed-root-capture:<issue>`. Lock contention or access denial is a normal-use trigger. Other preparation/I/O failure branches also add details. The brief forbids output changes and says to leave a differing class unchanged, so both NFC managed-repository partial files are retained verbatim. See `BUG-20261215-launcher-s7-install-failure-detail`.

Consequently `ManagedPackageVerifier` and `BoundedArchiveReader` remain needed by that repository and the deferred held-root Setup path. Core's corresponding verifier/plan/reader and held-root repository seam are internal; no public equivalent can replace those calls in this slice. First-install and recovery files, including `FileSystemManagedSetupRecoveryExecution.cs:813`, remain unchanged.

## Local result

- Replaced the installed-launcher repository body with a Core adapter. Strict parsing still calls NFC's `ManagedPackageVerifier.TryReadCanonicalManifest`; product values and all seven verification limits come from existing NFC owners. The mandatory Core admission codec uses the existing NFC wire record/generated metadata and original JSON settings, and delegates generic identity checks to Core. No new SHA or path predicate was added.
- Extended the existing translation/dependency files for package facts, launcher identity/results and a forwarding executable lease. Disposal and final-start validation go to the same live Core lease; no custody is reacquired in NFC.
- No Application, Contracts, package-version, first-install, recovery, screen, firmware, state-path, layout or file-name changes. Both ordinary managed-repository partials, `ManagedPackageVerifier` and `BoundedArchiveReader` remain unchanged under the stop condition.
- Retargeted existing installed-launcher tests through the adapter's default composition. Every surviving test body/assertion is unchanged. No test moved to another NFC file.

## Test removals awaiting caller approval before any push

| Removed NFC case | Why the exact case cannot be kept | Core coverage / retained NFC evidence |
| --- | --- | --- |
| `AddedChildAfterManifestProofFailsClosedAndReleasesCustody` | The deterministic after-manifest/before-lease hook is now Core's internal `RepositoryOperations.BeforeLeaseCreation`; no public adapter seam exposes that point. | Core's exported `docs/core/modules/Launcher.md`, Held executable lease test map, names `StableManagedExecutableLaunchLeaseTests.AddedChildAfterManifestProofFailsClosedAndReleasesCustody`. Core repository passes custody to `StableManagedExecutableLaunchLease.TryCreateAsync`, whose closed-tree revalidation returns `UnsafePath` and releases failures in `finally`. NFC retains `RepositoryLeaseRejectsLateChildBeforeLauncherProcessStart` and both held-mutation tests. |
| `AcquireLaunchLeaseDoesNotPreReadExecutableBytes` | NFC's injected bounded-read delegate is gone; Core's metadata reader is internal and cannot be observed through that delegate. Adding a dummy callback would not observe the actual reads. | Core `Repository/FileSystemInstalledLauncherRepository.cs:119` returns identity before full-content proof or executable opening when `verifyExecutableBytes` is false; `AcquireLaunchLeaseAsync` then hashes in the stable lease. Core's documented `StableManagedExecutableLaunchLeaseTests.VerifiedTreeDoesNotRehashContentButOuterLauncherDoes` characterizes this split. NFC retains exact identity and same-length-content refusal tests. |

Core test source is not part of the supplied export; these are the exported Core test map and inspected behavior, not a fresh test execution or claim of reviewed test bodies. Neither removal has caller approval yet.

## Guard changes

Only the installed-launcher file's obsolete baseline allowances were deleted from `docs/architecture/concept-owner-baselines.json`:

- `sha256`: 2 -> 0.
- `hex`: 2 -> 0.
- `path-guard`: 1 -> 0.

No allowance increased. Architecture behavior/dependency assertions were not changed.

## Reuse

Searched: `git --no-pager grep -n -E 'FileSystemManagedVersionRepository|FileSystemInstalledLauncherRepository|BoundedArchiveReader|ManagedPackageVerifier' -- src tests/NvtFwCombiner.Architecture.Tests` located the repository/verifier copies; reused Core `Launcher/Repository/FileSystemInstalledLauncherRepository.cs`. `git --no-pager grep -n -E 'ManagedVersionAdmissionFileDocument|CoreExperienceTranslation|CoreExperienceDependencies|TryReadCanonicalManifest' -- src/NvtFwCombiner.VersionManagement.Infrastructure` located the existing policy, wire types and translation files, which the adapter reuses.
Duplication: copies added 0 generic mechanisms, copies removed 1 (installed-launcher repository verification/topology/custody). The added mandatory wire/type adapters reuse NFC's existing admission document and manifest policy; ordinary managed repository, verifier and bounded reader copies remain for the documented stop condition and deferred Setup consumers.

## Changed files and size

| File (repository relative) | Added / deleted lines from `git diff --numstat` |
| --- | --- |
| `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs` | +66 / -0 |
| `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceTranslation.cs` | +38 / -0 |
| `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemInstalledLauncherRepository.cs` | +12 / -253 |
| `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemInstalledLauncherRepositoryTests.cs` | +0 / -54 |
| `docs/architecture/concept-owner-baselines.json` | +0 / -3 |
| `docs/handoff/1.3.0/WS-LAUNCHER-S7.md` | New local record |
| `docs/handoff/bugs/BUG-20261215-launcher-s7-install-failure-detail.md` | New compatibility stop-condition record |
| `docs/handoff/bugs/BUG-20261215-launcher-s7-constructor-order.md` | New fixed local-review finding record |

`src/`: +116 / -253, net -137 physical lines. `tests/`: +0 / -54, net -54 physical lines.
Tracked `src/**/*.cs` and `src/**/*.axaml` nonblank total: base 175,171; local 175,033; net -138.
11 existing test methods survive with their assertions; 2 methods removed, none moved or added.

## Review and verification handoff, 2026-12-15

- Single writer: primary runtime. Read-only independent reviewer: `/root/review_s7`, inherited runtime model, `reviewer` role configured with high reasoning effort, no author conversation supplied. Selection: bounded independent R2 architecture/custody/compile inspection. Its only mutable authority was none.
- Round 1 found one P1: policy and limits constructor arguments reversed. Corrected locally; see `BUG-20261215-launcher-s7-constructor-order`.
- Round 2 inspected the corrected adapter and unchanged remaining diff. No unresolved P0-P3 findings in the changed scope; reviewer verdict `PASS` **only for local static review**. Final adapter SHA-256: `e848cabb74733d47d7e5b7fd2a266bacac4403a73282d9a257fd18d9f76839fc`.
- Primary and reviewer read the touched C# files for unused/missing usings (IDE0005), IDE0046, CA1062, CA2000 and CS1591. No remaining issue confirmed by inspection; no analyzer or compiler pass is claimed.
- Actual checks: `git --no-pager diff --check` returned no output; `git --no-pager diff --numstat -- src tests` produced the counts above; `git --no-pager ls-files --eol -m` showed all five modified tracked files as `i/lf w/lf attr/text eol=lf`. New evidence files were written as UTF-8 with LF. Static inventory confirmed the three baseline reductions and the two test removals.
- Not executed by explicit caller instruction: any build, analyzer, test, verifier, restore, download or heavy workload. No heavy-work slot was acquired because no such workload was started.
- Remaining: caller approves the two named test removals before any push, runs the requested verifier and four Release test projects with the existing test-area environment through its heavy-work queue/slots, and supplies any required exact-head review/CI evidence after committing. Ordinary repository adoption stays blocked until the recorded compatibility difference is resolved in an authorized slice. Nothing is integrated or published, and this partial patch is not declared integration-ready.
