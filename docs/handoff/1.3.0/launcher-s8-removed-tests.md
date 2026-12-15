# Launcher slice 8: 42 removed or renamed tests, checked against Core 0.9.13

Time of check: 2026-12-15 15:00. Core source: tag `core-v0.9.13` (251e72c39), `tests/Nvt.Core.Tests/Launcher/Recovery/`.
Method: the removed list was rebuilt from `git diff HEAD` of the test files (43 public names gone, one is a `Dispose` helper, so 42 tests; all 42 are in the codex report). Every claimed Core counterpart was found by name, and both bodies were read side by side. Core tests were not run here.

## A. Same name in Core, assertions compared: equal or stronger (8)

| NFC test | Core test | Difference |
| --- | --- | --- |
| ProbeCustodyBlocksSameNameWriteRenameAndDelete | same, ManagedSetupRecoveryProbeTests | Same three blocked operations and tree snapshot. Fixture only. |
| MarkerWriteCancellationReleasesNativeHandle | same, ManagedSetupMaterializerTests | Core also moves the parent directory away and back. |
| MaterializerPromotesClosedRootAndMarkerLifecycle | same | Same file contents, marker lifecycle, install count 1. |
| MaterializerNeverOverwritesExistingRoot | same | Same RecoveryRequired, install count 0, sentinel intact. |
| MaterializerRetainsMarkerWhenPostPromotionVerificationDetectsTamper | same | Same. Core uses a synthetic repository, NFC used its own test double. |
| MarkerPhaseAdvanceRevalidatesAfterAdversarialProofHook | same, ManagedSetupCleanupTests | Core also asserts the late child file is still there. |
| MarkerDeleteRevalidatesAfterAdversarialProofHook | same | Same. Core also asserts `IsSuccess` of the first step. |
| PrePromotionFailureRetainsMarkerAndOwnedStaging | same | Same SourceChanged, Residue, marker and staging container. |

## B. Different name in Core, assertions compared: equal or stronger (3)

| NFC test | Core counterpart | Difference |
| --- | --- | --- |
| ProbeMapsStableCustodyFailures | FailedObservationNeverMutates | Same four rows. Core also asserts no transaction and an unchanged tree. |
| EmbeddedPayloadSourceInspectsAndCapturesExactResources | EmbeddedCapturePreservesExactBytesAndRejectsLauncherDrift | Same copy-and-compare. Core adds the drift refusal. Core uses a synthetic executable, NFC used the real ready-probe exe and NFC descriptor builder. |
| ClosedRootCustodyBlocksContentMutationAndRejectsLateTopologyAtMarkerProofBoundary | ClosedRootTopologyDriftRetainsMarker | Same blocked content write, RecoveryRequired, marker and foreign file. NFC asserted `topologyMutationBlocked == false`. Core writes the foreign file without a catch, so a block would fail the test. |

## C. Counterpart covers only part of the removed test (5)

| NFC test | Core counterpart | What Core does not assert |
| --- | --- | --- |
| PersistentRepositoryStagingSharingContentionExhaustsExactBudget | StagingCleanupStopsAfterTwentyContendedAttempts | The same 20 attempts, state and 19 delays of 250 ms. Missing: issue is RecoveryRequired, no installation, root absent, marker kept (Core asserts only `!IsSuccess`). Core uses a synthetic repository, NFC used the real repository. |
| RepositoryStagingDeletionRequiresNativeAbsenceProof | OwnedObserverKeepsStatusMapping (AccessDenied row) | Observer level only: AccessDenied gives ChangedOrUnsafe once. Missing: whole materializer gives RecoveryRequired after exactly one attempt, root absent, marker kept. Core's `PendingOwnedDeletionIsObservedAndNotDeletedAgain` is a different case (DeletePending). |
| PersistentRepositoryStagingHolderExhaustsExactBudgetWithoutPromotion | PendingOwnedDeletionIsObservedAndNotDeletedAgain | Synthetic DeletePending observation. The physical holder (a real open handle) is not exercised. |
| RepositoryStagingReplacementAfterOwnedDeleteFailsAndSurvives | ReplacedStagingChildIsRejectedAsChanged | Replacement after a contention retry gives ChangedOrUnsafe. Missing: replacement during OwnedDeletionPending, the replacement file survives, RecoveryRequired, marker kept. |
| PostPromotionCaptureCancellationRetainsStagingPhaseRecoveryEvidence | CancellationAfterPromotionIsRecoveryOwned | Same RecoveryRequired, root and marker. Missing: marker `phase == "staging"` in this case. `FailureAtEveryDurableBoundaryRetainsPrefix("AfterPromotion")` asserts phase `staging` with an IOException at the same boundary. |

## D. Renamed, kept (1)

| NFC test | Now | Dropped |
| --- | --- | --- |
| MaterializerPromotesRealPackageAndMatchesEverySourceArchiveMember | CoreCompositionPromotesRealPackageAndMatchesEverySourceArchiveMember | Only the internal cleanup-callback count. Byte, layout and marker assertions stay. |

## E. No equivalent in Core tests (25)

Searched by name and by topic across all `Launcher/Recovery` Core tests. A "nearby" test is listed only when it covers part of the topic.

| NFC test | Nearby Core test, not equal |
| --- | --- |
| ProbeReportsChangedWhenPostReadCustodyRevalidationFails | none |
| ProbeNeverAdmitsHeldFileRemovalReplacementRaceAsExactReplacement | none |
| MaterializerRetainsRootAdmissionIssue | RootAdmissionRejectsUnsafeSpelling (path spelling only) |
| MaterializerRetainsInternalAdmissionIssue | none |
| FinalDestinationAdmissionRejectsRacedResidueBeforeSourceAccess | EarlyStagingRejectsARecreatedFinalManagedRoot (recovery execution, not the materializer) |
| DestinationCustodyBlocksExactParentSwapBeforeSourceAccess | none |
| HandleBoundCreateCollisionsReturnRecoveryRequired | none |
| ReservedMarkerHandleRaceReturnsRecoveryRequired | none |
| ReservedEntryTypeRaceReturnsRecoveryRequired | none |
| RenameBufferUsesDocumentedFileNameOffset | none |
| RepositoryStagingSwapIsBlockedBeforeHeldChildDeletion | HeldDeleteBlocksRenameBeforeIdentityAndTopologyRevalidation (recovery execution) |
| StagingSwapAttemptBeforeFirstCopyCannotWriteOutsideRoot | none |
| RealPackageNestedJunctionRaceFailsClosedWithoutExternalWriteOrPromotion | none |
| PostPromotionContradictionReturnsRecoveryAndRetainsMarker | ClosedRootTopologyDriftRetainsMarker (different trigger) |
| CompletionHoldsExactMarkerWhileRevalidatingRoot | MarkerDeleteRevalidatesAfterAdversarialProofHook (different boundary) |
| RealPackageFirstInstallRetriesOneTransientRepositoryStagingCleanupAndCompletes | none (Core has only the exhaust-budget case) |
| TransientRepositoryStagingSharingContentionRetriesAndCompletes | none (same) |
| TerminalRepositoryStagingNativeStatusFailsWithoutRetry | none |
| OwnedRepositoryStagingNativeAbsenceCompletesInstallation | none |
| NonemptyRepositoryStagingFailsBeforeAnyDeleteAttempt | ObserversRejectNonemptyChildAndReleaseHandles (observer level, no materializer) |
| RepositoryStagingFileSubstitutionFailsBeforeAnyDeleteAttempt | ObserversRejectNonDirectChildren (observer level) |
| RepositoryStagingReparseSubstitutionFailsBeforeAnyDeleteAttempt | ObserversRejectReparseChild (observer level) |
| RepositoryStagingCleanupCancellationPreservesRecoveryEvidence | none |
| PreexistingRepositoryStagingDeletePendingIsTerminal | PendingOwnedDeletionIsObservedAndNotDeletedAgain (different setup) |
| WholeRootPromotionTransfersCustodyWithoutReplacementWindow | none |

Totals: A 8 + B 3 = 11 equal or stronger. C 5 partial. D 1 renamed. E 25 no equivalent. 11 + 5 + 1 + 25 = 42.

## Guard changes (4, none removed, skipped or disabled)

1. `ManagedSetupUsesHandleCustodyInsteadOfPathMoveOrRecursiveDelete`
2. `ManagedSetupReusesTheSingleManagedPackageVerifier`
3. `ManagedSetupRecoveryDiagnosisKeepsObservationAndDecisionInOwningLayers`
4. `FirstInstallationProgressUsesTheExistingMeasuredPathAndOneUiProjection`

Details are in `launcher-s8-setup-recovery.md` (section "Architecture guard changes").
