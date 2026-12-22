# BUG-20261222-ctrlram-run-failure-during-uismoke: CtrlRAM runs intermittently fail in the full UI suite

Status: suspected
Severity: P2
Found: 2026-12-22, Codex, full UiSmoke on 502f76b09f158c993470615389a5222e295fab15
Where: tests/NvtFwCombiner.UiSmoke.Tests/ShellViewModelTests.CtrlRamRuntimeRefresh.cs:91 and ShellViewModelTests.AbCtrlRamAuthoring.cs:145
Observed: CtrlRamStartupEnvironmentPublicationRefreshesLoadedInputs(true, true) and AbCtrlRamOutputConfirmationBuildsSelectedBanks(Both, null) reported the generic Step: run failure during the 3386-case suite. These paths execute ViewModels without opening the changed modal.
Expected: The existing valid CtrlRAM fixtures execute successfully.
Evidence: D:/NvtFwCombiner-TestArea/auditfix/uismoke-initial.log and uismoke-initial.trx retain the failures. Restoring all three changed production files to base 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4 and running both complete test methods in isolation passed 9/9; baseline-ctrlram.log and baseline-ctrlram.trx retain that result. Candidate production source was restored afterward. The baseline run does not prove a pre-existing cause or diagnose the full-suite failure.
Owner: unassigned
Resolution: No runtime fix in the audit130 layout task. A subsequent full candidate run follows the layout test-expectation correction; report its actual result separately. If the failure recurs, retain typed run/report diagnostics and investigate suite state or resource contention before changing a timeout or firmware behavior.
