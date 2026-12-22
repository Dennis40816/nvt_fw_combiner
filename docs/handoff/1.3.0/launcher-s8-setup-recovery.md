# Launcher slice 8: local adoption and package blockers

## Admission and state

- Base: `797bdfb8b1538e41e6cd5ecc3135ef394e449a17`; branch: `feature/1.3.0/launcher-s8-setup-recovery`; intended integration: `feature/1.3.0/launcher-core-adoption`.
- Risk: R2 under ADR 0083. Single writer: Codex/GPT-6. Authorized: local worktree edits only; no builds, tests, downloads, commits, push or GitHub writes. Package pins and all inward ports/models remain unchanged.
- Planned: adopt first-install materialization, filesystem recovery, diagnosis/execution and setup coordination through the pinned 0.9.13 package.
- Locally changed: Core owns materialization, its promoted transaction/custody, payload capture and marker/lifetime observation. Existing Infrastructure translation/dependency owners carry NFC values, strict codecs, product policy and limits. Host selects the new materializer composition.
- Blocked and retained: filesystem recovery execution/evidence, Application recovery diagnosis/execution, setup orchestration and the recovery-only closed-root verifier, as detailed below. This is a partial slice, not full slice-8 completion or integration readiness.
- Owner search performed before edits: concept-owner index (`ManagedSetup|FirstInstallation|Recovery`, no matching row), the specified inventory rows, public/internal Core declarations, NFC producer/caller ports and tests. `reuse` Core public owners; `extend-owner` `CoreExperienceTranslation` / `CoreExperienceDependencies`; `reject-duplicate` additional translators and custody workarounds.
- Firmware bytes/ranges, wire/schema formats, filenames/layout, screens and exit codes: no edits. `ManagedSetupTransactionCodec` and `ManagedSetupTransactionDocuments` remain unchanged. No forbidden process/handoff/bootstrap/admission-codec class changed.

## Changed files and measured size

The following is the final `git --no-pager diff --numstat`, separated by `src/` and `tests/`. Nonblank counts include comments, usings and braces, exclude whitespace-only lines, and compare `git show HEAD:<file>` with local files (deleted files count as zero).


src/

| File | Added | Removed |
| --- | ---: | ---: |
| src/NvtFwCombiner.Bootstrap/ManagedDistributionLauncherHostServices.cs | 1 | 1 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceDependencies.cs | 98 | 0 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/CoreExperienceTranslation.cs | 87 | 0 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.Helpers.cs | 0 | 288 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.Transaction.cs | 0 | 175 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedFirstInstallationRootMaterializer.cs | 29 | 366 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedProcessLifetimeProbe.cs | 7 | 3 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryProbe.cs | 8 | 188 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedDistributionLauncherRuntime.cs | 21 | 482 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsManagedSetupPathCustody.Native.cs | 0 | 158 |
| src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/WindowsManagedSetupPathCustody.cs | 0 | 557 |
| **Total** | **251** | **2218** |
Net: -1967 lines.

tests/

| File | Added | Removed |
| --- | ---: | ---: |
| tests/NvtFwCombiner.Architecture.Tests/HostInfrastructureBoundaryTests.FirstInstallationProgress.cs | 7 | 2 |
| tests/NvtFwCombiner.Architecture.Tests/HostInfrastructureBoundaryTests.VersionRegistry.cs | 23 | 24 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.Admission.cs | 31 | 65 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.Custody.cs | 10 | 354 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.Progress.cs | 2 | 3 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.RealPackage.cs | 5 | 714 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.Support.cs | 19 | 215 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedDistributionLauncherRuntimeTests.cs | 2 | 454 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryProbeTests.Helpers.cs | 18 | 139 |
| tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ManagedSetupRecoveryProbeTests.cs | 4 | 164 |
| **Total** | **121** | **2134** |
Net: -2013 lines.

Measured affected nonblank src lines: 3174 -> 1304; net -1870.


Other added files: this report and the two bug-ledger records linked below. No test case moved between test projects.

## Composition and retained classes

The public Core materializer receives a public Core repository configured with existing NFC `Product`, `PackagePolicy`, `PackageLimits` and `AdmissionCodec`. The public Core payload source creates its own capture; the NFC wrapper retains and returns that public capture to materialization. No internal content interface or installer delegate is implemented. The strict descriptor reader preserves `ParseStrict(maximumDepth:12)`, NFC schema and generated JSON metadata. The seed factory preserves `allowUnboundSeedTemplate: true`. The existing admission codec is reused unchanged.

Core paths below are relative to the read-only pinned Launcher export.

| Retained NFC class | Reason / exact package blocker |
| --- | --- |
| `FileSystemManagedFirstInstallationRootMaterializer.Helpers` (only its three existing tree-limit methods) | Unchanged NFC recovery execution still calls `CreateSetupTreeLimits`. Core materializer's typed helpers are internal (Recovery/FileSystemManagedFirstInstallationRootMaterializer.Helpers.cs:15,24), and its scalar helper is private; none is public. The formulas and the existing boundary assertions remain; all other helper logic and `.Transaction` were removed. |
| `FileSystemManagedSetupRecoveryExecution` | `Recovery/ManagedSetupRecoveryPlanning.cs:40` declares internal `ManagedSetupRecoveryExecutionToken`; successful evidence construction/fields are internal at `:56,72-75`. `Recovery/Execution/ManagedSetupRecoveryExecution.cs:67,79` hides request construction/token. NFC ports cannot translate these facts or live execution authority. |
| Application `ManagedSetupRecoveryDiagnosis` / `ManagedSetupRecoveryExecution` coordinators and policy | Core transaction construction (`Recovery/ManagedSetupRecoveryDiagnosis.cs:94`) and plan/evidence (`Recovery/ManagedSetupRecoveryPlanning.cs:98,120`) are internal. Existing NFC plan/evidence models cannot be populated completely from Core. No opaque side table or replacement port was added. |
| `ManagedSetupClosedRootVerifier` | Counterpart is internal at `Recovery/ManagedSetupClosedRootVerifier.cs:16`; retained NFC recovery still consumes this class. |
| Application `ManagedInstallationSetup` / `ManagedFirstInstallationExperience` | Core `Setup/FirstInstallationAttempt.cs:56,463` requires `HoldsStatePath` custody, but `Persistence/VersionManagerStateStore.cs:64` makes `IVersionManagerWriteLeaseCustody` internal. The existing NFC writer-result port cannot supply that Core authority. Bypassing the port or changing its model was not authorized. |

`WindowsManagedSetupPathCustody` and `.Native`, and the materializer `.Transaction` implementation were removed; Core's public materializer owns those internal mechanics. No additional normal-use behavior difference was established in the adopted classes.

## Three owner-approved differences: actual state

1. **User-visible post-promotion result, partially adopted:** Core materializer failures after promotion return `RecoveryRequired`, projected to NFC's existing materialization issue/outcome. The screen already says `The installation needs recovery before continuing.` (`DistributionLauncher/LauncherWindow.axaml.cs:308`), unchanged. Later setup coordination/state-read/cleanup exceptions remain in the retained `ManagedInstallationSetup`; the full accepted convergence is **not delivered** while that owner is blocked.
2. **User-visible installer size, adopted:** Core payload inspection/capture and materialization use **200,000,000 bytes**. The owner's v1.2.1 Launcher size, **90,407,345 bytes**, is admitted by that limit. `RunningInstallerUsesCoreExecutableCeiling` adds those two admitted sizes and one-over rejection as typed outcome assertions. Tests were not run.
3. **Recovery-visible interrupted removal, no difference found:** The independent review (2026-12-15) compared `FileSystemManagedSetupRecoveryExecution.cs:813` with Core `Recovery/Execution/FileSystemManagedSetupRecoveryExecution.Manifest.cs:186`. Both pass the version directory (`custody.RootPath` plus `versionRoot`) to `ReadAdmissionAsync`, which appends `.managed-admission.v1.json` itself (`FileSystemManagedVersionRepository.cs:369`). The two lines are identical. The earlier claim that the full file name is passed was wrong, so the bug record for it was removed.

Normal-use bug record: [post-promotion setup exception](../bugs/BUG-20261215-setup-post-promotion-exception.md). It stays open. It exists before this slice, and this slice does not change it. Evidence is static source comparison, not runtime reproduction.

## Tests retargeted, removed and moved

Retargeted existing no-hook tests use a real package and the public embedded-payload source/capture rather than synthetic NFC copying. Existing observable assertions are retained, including complete independent ZIP-member length/hash comparisons against ordinary installation, complete root entry names, marker lifecycle, held custody, one-shot launch lease, stage-local actual byte progress, strict descriptor admission, full marker facts, and process lifetime roles. Three new size-boundary theory rows and complete marker encoding assertions for the existing three phase rows were added. No expected firmware bytes were changed.

The original `MaterializerPromotesRealPackageAndMatchesEverySourceArchiveMember` additionally asserted an internal cleanup callback count. Its complete byte/layout/marker assertions remain in `CoreCompositionPromotesRealPackageAndMatchesEverySourceArchiveMember`; the callback-count subcase cannot be retained publicly and is listed below.

Each removed named case is listed below. All files are under `tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/`. `Runtime` abbreviates `ManagedDistributionLauncherRuntimeTests`. Core counterpart paths have prefix `tests/Nvt.Core.Tests/Launcher/Recovery/`. Source evidence was read using `git --no-pager show core-v0.9.13:<path>`; it does **not** establish that Core tests ran.

Reason H: needs internal setup/fault/revalidation constructor hooks. Reason C: calls a private custody/helper or substitutes an internal content capture/synthetic installer. These seams are not recreated. Where no equivalent pinned Launcher test was found, the gap is explicit; a nearby test is not claimed as equal coverage.

| NFC file / removed case | Reason | Pinned Core counterpart or coverage gap |
| --- | --- | --- |
| `ManagedSetupRecoveryProbeTests.cs` / `ProbeMapsStableCustodyFailures` | H | `ManagedSetupRecoveryProbeTests.Boundaries.cs` — `FailedObservationNeverMutates` |
| `ManagedSetupRecoveryProbeTests.cs` / `ProbeReportsChangedWhenPostReadCustodyRevalidationFails` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `ManagedSetupRecoveryProbeTests.cs` / `ProbeCustodyBlocksSameNameWriteRenameAndDelete` | H | `ManagedSetupRecoveryProbeTests.cs` — `ProbeCustodyBlocksSameNameWriteRenameAndDelete` |
| `ManagedSetupRecoveryProbeTests.cs` / `ProbeNeverAdmitsHeldFileRemovalReplacementRaceAsExactReplacement` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.Admission.cs` / `MaterializerRetainsRootAdmissionIssue` | C | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.Admission.cs` / `MaterializerRetainsInternalAdmissionIssue` | C | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `FinalDestinationAdmissionRejectsRacedResidueBeforeSourceAccess` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `DestinationCustodyBlocksExactParentSwapBeforeSourceAccess` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `MarkerWriteCancellationReleasesNativeHandle` | H | `ManagedSetupMaterializerTests.cs` — `MarkerWriteCancellationReleasesNativeHandle` |
| `Runtime.cs` / `HandleBoundCreateCollisionsReturnRecoveryRequired` | C | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `ReservedMarkerHandleRaceReturnsRecoveryRequired` | C | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `ReservedEntryTypeRaceReturnsRecoveryRequired` | C | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `RenameBufferUsesDocumentedFileNameOffset` | C | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `EmbeddedPayloadSourceInspectsAndCapturesExactResources` | C | `ManagedSetupRootAndCaptureTests.cs` — `EmbeddedCapturePreservesExactBytesAndRejectsLauncherDrift` |
| `Runtime.cs` / `MaterializerPromotesClosedRootAndMarkerLifecycle` | C | `ManagedSetupMaterializerTests.cs` — `MaterializerPromotesClosedRootAndMarkerLifecycle` |
| `Runtime.cs` / `RepositoryStagingSwapIsBlockedBeforeHeldChildDeletion` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.cs` / `MaterializerNeverOverwritesExistingRoot` | C | `ManagedSetupMaterializerTests.cs` — `MaterializerNeverOverwritesExistingRoot` |
| `Runtime.cs` / `StagingSwapAttemptBeforeFirstCopyCannotWriteOutsideRoot` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.Custody.cs` / `RealPackageNestedJunctionRaceFailsClosedWithoutExternalWriteOrPromotion` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.Custody.cs` / `MaterializerRetainsMarkerWhenPostPromotionVerificationDetectsTamper` | H | `ManagedSetupMaterializerTests.cs` — `MaterializerRetainsMarkerWhenPostPromotionVerificationDetectsTamper` |
| `Runtime.Custody.cs` / `ClosedRootCustodyBlocksContentMutationAndRejectsLateTopologyAtMarkerProofBoundary` | H | `ManagedSetupMaterializerTests.cs` — `ClosedRootTopologyDriftRetainsMarker` |
| `Runtime.Custody.cs` / `MarkerPhaseAdvanceRevalidatesAfterAdversarialProofHook` | H | `ManagedSetupCleanupTests.cs` — `MarkerPhaseAdvanceRevalidatesAfterAdversarialProofHook` |
| `Runtime.Custody.cs` / `MarkerDeleteRevalidatesAfterAdversarialProofHook` | H | `ManagedSetupCleanupTests.cs` — `MarkerDeleteRevalidatesAfterAdversarialProofHook` |
| `Runtime.Custody.cs` / `PostPromotionContradictionReturnsRecoveryAndRetainsMarker` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.Custody.cs` / `CompletionHoldsExactMarkerWhileRevalidatingRoot` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.Custody.cs` / `PrePromotionFailureRetainsMarkerAndOwnedStaging` | H | `ManagedSetupMaterializerTests.cs` — `PrePromotionFailureRetainsMarkerAndOwnedStaging` |
| `Runtime.RealPackage.cs` / `RealPackageFirstInstallRetriesOneTransientRepositoryStagingCleanupAndCompletes` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `TransientRepositoryStagingSharingContentionRetriesAndCompletes` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `PersistentRepositoryStagingSharingContentionExhaustsExactBudget` | H | `ManagedSetupCleanupTests.cs` — `StagingCleanupStopsAfterTwentyContendedAttempts` |
| `Runtime.RealPackage.cs` / `TerminalRepositoryStagingNativeStatusFailsWithoutRetry` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `RepositoryStagingDeletionRequiresNativeAbsenceProof` | H | `ManagedSetupCleanupTests.cs` — `PendingOwnedDeletionIsObservedAndNotDeletedAgain` |
| `Runtime.RealPackage.cs` / `OwnedRepositoryStagingNativeAbsenceCompletesInstallation` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `PersistentRepositoryStagingHolderExhaustsExactBudgetWithoutPromotion` | H | `ManagedSetupCleanupTests.cs` — `PendingOwnedDeletionIsObservedAndNotDeletedAgain (synthetic pending observation; physical holder variant not identical)` |
| `Runtime.RealPackage.cs` / `NonemptyRepositoryStagingFailsBeforeAnyDeleteAttempt` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `RepositoryStagingFileSubstitutionFailsBeforeAnyDeleteAttempt` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `RepositoryStagingReparseSubstitutionFailsBeforeAnyDeleteAttempt` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `RepositoryStagingReplacementAfterOwnedDeleteFailsAndSurvives` | H | `ManagedSetupCleanupTests.cs` — `ReplacedStagingChildIsRejectedAsChanged (related replacement rejection; different injection boundary)` |
| `Runtime.RealPackage.cs` / `RepositoryStagingCleanupCancellationPreservesRecoveryEvidence` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `PreexistingRepositoryStagingDeletePendingIsTerminal` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `WholeRootPromotionTransfersCustodyWithoutReplacementWindow` | H | **No equivalent case found in pinned Launcher tests; coverage gap.** |
| `Runtime.RealPackage.cs` / `PostPromotionCaptureCancellationRetainsStagingPhaseRecoveryEvidence` | H | `ManagedSetupMaterializerTests.cs` — `CancellationAfterPromotionIsRecoveryOwned` |
| `Runtime.RealPackage.cs` / `MaterializerPromotesRealPackageAndMatchesEverySourceArchiveMember` | C | `ManagedSetupMaterializerTests.cs` — `MaterializerPromotesClosedRootAndMarkerLifecycle; complete real-package byte assertions retained locally under CoreCompositionPromotesRealPackageAndMatchesEverySourceArchiveMember; no Core equivalent for exact cleanup-attempt count` |

Removed/renamed named cases: **42** (one is the archive test's retargeted rename described above). Moved across projects: **0**. The caller must approve this complete removal list before any future push; no push is authorized or attempted here. Coverage gaps and unexecuted gates prevent an integration-ready claim.

## Architecture guard changes

Four existing guards changed; none was removed, skipped or disabled:

- `ManagedSetupUsesHandleCustodyInsteadOfPathMoveOrRecursiveDelete`: remove reads of deleted implementation files; retain no-path-move/no-recursive-delete and remaining native custody assertions; assert Core materializer delegation with held capture and the codec/layout/seed binding, plus absence of retired NFC custody.
- `ManagedSetupReusesTheSingleManagedPackageVerifier`: retain NFC ordinary-repository verifier assertions and the single local declaration count; assert Setup's public Core repository receives the same NFC strict package policy, limits and admission codec. Generic Setup mechanics now belong to Core, as already true of installed-launcher verification.
- `ManagedSetupRecoveryDiagnosisKeepsObservationAndDecisionInOwningLayers`: replace displaced marker/lifetime member checks with Core delegate, strict NFC codec and exact protocol/job-prefix checks. Preserve all remaining inward-port, read-only/no-process, one-parser, marker-bound, and retained lifetime observer assertions. Materializer codec binding replaces references to its removed direct I/O helpers.
- `FirstInstallationProgressUsesTheExistingMeasuredPathAndOneUiProjection`: retain Application/ordinary repository/archive/UI measured-progress assertions; assert the Core materializer receives the progress projection and strict unbound seed factory. The real-package progress test retains all byte totals, monotonic stage-local counters, completion and ordering assertions.

## Review and verification

- Review rounds: 1 primary static review, 2 independent read-only review by `/root/s8_review` (`inherits parent`, reviewer tool high reasoning). Independent review corrected the initial overly restrictive materializer-blocker assessment; public composition was completed within that same second round. Final review found no remaining P0-P3 issue in the changed patch.
- Exact-source evidence: SHA-256 `281bac01add3e31b12b408e19f96520ba81985858b143cf22fc1c13ae7a9efdd` of UTF-8 bytes of `((git --no-pager diff -- src tests) -join "\n") + "\n"` (where the separators denote real newlines). Both writer and reviewer measured this source/test diff against the stated base.
- Scoped Polytail: **PASS-WITH-HUMAN-GATE for the local partial patch**; **FAIL for full slice-8 completion**, because the documented internal recovery/writer APIs prevent the remaining requested adoption. Neither verdict certifies compile/test/CI success or integration readiness.
- All changed nondeleted `.cs` files inspected for IDE0005, IDE0022, IDE0046, IDE0370, CA1062, CA2000 and CS1591. New methods use block bodies; public codec marker inputs are checked; disposable custody transfers have narrowly scoped ownership explanations. No new null-forgiving expression in production code.
- `git --no-pager diff --check`: passed. `git --no-pager ls-files --eol -m`: modified nondeleted tracked files use `i/lf w/lf attr/text eol=lf`.
- Builds, verifiers and tests: **not run**, per owner. No slot was requested or heavy work started. Compile/analyzer/test success is unproven.
- Caller gates: `python scripts/verify.py --pre-push`, and Release tests for Application, Infrastructure, Bootstrap and Architecture projects, through the caller's heavy-work queue/slot. Test-area environment setup remains required when the caller executes them.
- No commit, integration, push or publication. Full slice remains blocked by the listed APIs; coverage removal approval remains outstanding.

## Reuse (owner wording)

Before writing code, look for an existing implementation of the same concept and reuse it. Report which copies of a concept you added and which you removed.
When you report, add two lines:
- Searched: the search you ran for each concept (for example the `git grep` terms) and the file you reused.
- Duplication: copies added N, copies removed N, and the concept name of each.

Searched: `rg -n 'ManagedSetup|ManagedInstallationSetup|ManagedFirstInstallation|Recovery'` on the inventory; `IManagedDistributionPayloadContent|ManagedSetupPayloadInstaller`, materializer/probe/codec/closed-root/custody declarations and public constructors in pinned Core; NFC callers in `src` / `tests`; `ProtocolNames|JobNamePrefix|ManagedProcessLifetimeLease.GetStatus`. Reused Core public materializer, embedded payload source and two probes, NFC strict marker/descriptor/admission owners and seed store, and the existing CoreExperienceTranslation/CoreExperienceDependencies.
Duplication: copies added 0; copies removed 4: first-install root materialization/promoted transaction, setup destination custody/native mapping, payload capture/copy mechanism, marker observation/phase projection. The lifetime probe is a retargeted adapter; its NFC mechanism remains for other callers. Recovery execution, setup coordination, closed-root proof and recovery tree-limit helpers remain due package boundaries.
