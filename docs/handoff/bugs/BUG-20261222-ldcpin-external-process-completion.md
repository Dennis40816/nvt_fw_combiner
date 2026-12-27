# BUG-20261222-ldcpin-external-process-completion: Full verification reports process completion failures

Status: open
Severity: P2
Found: 2026-12-22, primary Codex, feature/1.3.0/n109-ldc-label@cca28c054e9cda1580f010ef1840ccc62a6db56f
Where: artifacts/ldcpin-final-Infrastructure.out; artifacts/ldcpin-final-Bootstrap.out; artifacts/ldcpin-final-UiSmoke.out
Observed: Real-tool and process-lifetime cases report timeout, cleanup-incomplete or TerminationUnconfirmed; several otherwise unrelated workflow tests fail before publishing output.
Expected: Existing completion and constrained-output assertions pass on these ordinary test inputs.
Evidence: HeldOutputAfterNaturalExitIsBoundedAndReported, RealToolRunsNt51927GoldenCrcOnlyWithoutUnexpectedChanges, the nine non-manifest Bootstrap failures, and TpFirmwareConfirmationMatchesWrittenFile(NT51950, true, true). Original full logs retained unchanged.
Owner: unassigned
Resolution: Not fixed or attributed to machine load. Cause and repeatability require separately authorized diagnosis; no timeouts, output hashes or checks were changed.

## 2026-12-25: NVT Core 0.9.18 on 1.3.x

Core 0.9.18 (Core commit `8803378d`) fixes one cause of a false `cleanup-incomplete` or
`TerminationUnconfirmed`: the runner reported exit once the exit code was readable, while the child was still
tearing down and still held its output pipes. A debugger-based test in Core holds a child in that state.

On 0.9.17, a diagnostic Bootstrap run under build load on 2026-12-25 recorded this state: exit was observed
about 170 ms after start, `Process.ExitTime` was not yet set, and both output streams were still open at the
2 s grace.

Local results with 0.9.18:

- Bootstrap, four full rounds under build load: no `cleanup-incomplete` or `TerminationUnconfirmed` in any round.
  Rounds 2 to 4 passed 3619 with 6 skipped. Round 1 failed 7 with `external-tool.process.timeout` while other
  heavy jobs also ran.
- Infrastructure external-process filter (395 tests) with that extra load: 19 failed, mostly a test workspace
  still in use at deletion, plus `TerminationUnconfirmed` in cases that expect another result. The same
  filter run alone passed 395 of 395.
- Control on 0.9.17, run alone: 394 of 395. `HeldOutputAfterNaturalExitIsBoundedAndReported` failed with the same
  workspace-in-use error, so that test cleanup failure does not come from 0.9.18.

Four clean rounds do not prove that the failure cannot recur. The record stays open for the timeouts and the
test workspace cleanup failures.

## 2026-12-26: Held output and workspace cleanup

Cause: In `HeldOutputAfterNaturalExitIsBoundedAndReported` and `CancellationDuringHeldDrainEndsCanceledWithinDeadline`,
`cmd` started a background `ping` that inherited the disposable workspace as its current directory. Windows can
keep that directory in use after the direct child exits. Only the first test has the recorded deletion failure.

Correction: Both tests now pass `Path.GetTempPath()` to `CmdScript` with the absolute script path. The background
process still inherits the output pipe. The cleanup classification, cancellation and timing assertions are unchanged.
The corrected tests passed locally on 2026-12-26. This change does not resolve the other timeouts or unconfirmed terminations.

## 2026-12-26: Two lifetime tests report TerminationUnconfirmed

Both tests expect `OutputStreamHeldOpen`. Both got `TerminationUnconfirmed` in one full Infrastructure run on the
IC switch branch:

- `NvtFwCombiner.Infrastructure.Tests.ExternalTools.SystemExternalProcessRunnerLifetimeTests.OrphanHoldingOutputAfterExitStopsWithoutDetachingAndKeepsText`
- `NvtFwCombiner.Infrastructure.Tests.ExternalTools.SystemExternalProcessRunnerLifetimeTests.UncooperativeReaderIsDetachedAtDeadlineAndObservedLater`

The two tests then ran ten times on each of two trees, in alternation. The switch branch passed 20 of 20 test runs.
`1.3.x` at `d1047f946` passed 19 of 20: `UncooperativeReaderIsDetachedAtDeadlineAndObservedLater` failed with the
same result. The two trees have no difference in the external-process code or its tests, so the switch does not
cause the failure. No timeout or assertion changed. Cause not diagnosed.
