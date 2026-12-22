# BUG-20261215-retirement-bank-safety: Retirement removed compiled bank safety evidence

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, independent Codex reviewer, Task 53c uncommitted retirement patch
Where: AbCtrlRamRuntimeWiringTests.SecondBankFailurePreventsCommitAfterSuccessfulPreview, ParentValidationIsForwardedAtOriginalStage; AbCtrlRamAuthoringTests.BReferenceDiagnosticUsesOuterCoordinates
Observed: The tests' fixture used the retired frontend, but their independent assertions cover second-bank failure preventing all output commits, validator stage forwarding, and outer-coordinate diagnostics. Direct unit tests of range projection do not replace the compiled-bank execution witness.
Expected: Preserve the six existing rows using IC compiled bank fixtures and the same Application execution service. No compatibility compiler may be introduced.
Evidence: Removed tests assert writer.Count=0, empty committed bytes, exact processor call counts and the B-bank diagnostic source range [0x43000, 0x43002).
Owner: Codex primary integration.
Resolution: Migrate these fixture constructions to the current IC bank owner and execute all six rows; retain their original independent assertions.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-restored.trx:699 passed; bank atomicity, parent validation and B diagnostics retained.
