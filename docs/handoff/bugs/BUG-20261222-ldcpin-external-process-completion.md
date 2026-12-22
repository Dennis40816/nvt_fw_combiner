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
