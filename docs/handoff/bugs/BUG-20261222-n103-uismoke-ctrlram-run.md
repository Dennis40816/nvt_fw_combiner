# BUG-20261222-n103-uismoke-ctrlram-run: Two CtrlRAM run checks fail only in the observed full UiSmoke execution

Status: suspected
Severity: P2
Found: 2026-12-22, Codex/GPT-6, during N-103 verification, feature/1.3.0/n103-orphan-keys@5aeae0577cc78b70d305d6ac2858b30730d98dd3
Where: tests/NvtFwCombiner.UiSmoke.Tests/ShellViewModelTests.CtrlRamRuntimeRefresh.cs:91 and tests/NvtFwCombiner.UiSmoke.Tests/RunAndHexEditorTests.RunProgress.cs:139
Observed: Full UiSmoke reports failure for NvtFwCombiner.UiSmoke.Tests.CtrlRamWorkflowTests.CtrlRamStartupEnvironmentPublicationRefreshesLoadedInputs(true, false) and NvtFwCombiner.UiSmoke.Tests.RunAndHexEditorTests.TypedCompositionProgressReturnsToUiThread(ctrlram-replace), each with "Step: run. Open the Raw tab to inspect the report." Full result: 3372 passed, 2 failed, 0 skipped, total 3374.
Expected: Both run results succeed, per the assertions in those tests.
Evidence: The failing full-run uismoke.trx and uismoke.log, the scoped baseline-ctrlram.trx and candidate-ctrlram.trx, and the three later full-run reports are local evidence only, not committed repository files. The scoped runs of both methods passed 8/8 at base 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4 and at candidate 5aeae0577cc78b70d305d6ac2858b30730d98dd3. This does not prove a pre-existing or environment cause, and does not turn the failed full run into a pass.
Owner: unassigned
Resolution: The two assertions now print the loaded report JSON on failure in 3b60808e28c0ca632d6d1ccd8c18927943dfde23. Three full UiSmoke runs on that commit on 2026-12-22 each passed 3374 of 3374 tests, so the failure did not reproduce. Cause and user impact are still unresolved.
