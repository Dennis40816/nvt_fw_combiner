# BUG-20261222-general-merge-flaky: Render starts preparation after the test's wait

Status: fixed
Severity: P2
Found: 2026-12-22, Codex, investigating a CI flake at feature/1.3.0/general-merge-flaky@0c2c1f3218a1832382e84fcfcdfa3b81d02289a4.
Where: `tests/NvtFwCombiner.UiSmoke.Tests/GeneralWorkflowTests.RejectedEditVisibility.cs:61`; shared wait in `MergeOutputLayoutTestHost.cs:147`.
Observed: CI run 50837714553, job 156912905403, reports `GeneralMergeRejectedEditKeepsVisibleDiagnosis(rejectedAdmission: True, preparedBefore: False)` throwing `NullReferenceException` at line 61 on attempt 1, followed by a passing retry. The aggregate gate correctly refused the unrecorded flake.
Expected: Assertions inspect the completed preparation of the rendered input, including the rejected admission and retained coverage.
Owner: Codex, feature/1.3.0/general-merge-flaky.
Resolution: test-helper fix; validation below. No product behavior changed.

## Cause and ownership

The test assigns the unprefixed `mapping.Length = "2"` at
`GeneralWorkflowTests.RejectedEditVisibility.cs:27`. Its two-way TextBox binding
is declared in `src/NvtFwCombiner.Presentation.Avalonia/Views/GeneralMergeSourceFields.axaml:26`.
`HexTextInputBehavior.TextBox_OnTextChanged` normalizes that value and pads the
address (`Behaviors/HexTextInputBehavior.cs:139`), writing the normalized text
back at line 175. This is an actual text change, rather than just padding two
already-prefixed addresses (`KeepsAddressValue`, line 82).

The mapping property notification invokes
`ViewModels/MergePresentationViewModel.General.cs:269`. Its memory refresh
restarts General preparation: `RefreshGeneralMergeAuthoringState` clears
`_generalMergeAdmission` at line 86 and starts preparation at line 116.
`WorkflowInspectionLifecycle.cs:145` publishes the new task as `ActiveTask`.
The preparation publishes admission and refreshes the display before that
task finishes (`MergePresentationViewModel.General.cs:168`, line 187).

Previously, `MergeOutputLayoutTestHost.SettleAsync` awaited `ActiveTask` and
then called `Render()`. Rendering drains dispatcher jobs and layout, including
TextBox normalization. That could start another preparation after the task
being awaited had already completed. If the new preparation was still running,
the test dereferenced a temporarily null admission. Worker scheduling determined
whether it finished before the assertion.

This is a test synchronization defect. The product correctly invalidates and
recomputes admission when an input changes. The shared test helper now renders
before capturing and awaiting the current `Inspection.ActiveTask`, then renders
the completed result. The existing 10-second watchdog and every assertion are
unchanged. There are no sleeps, retries, extra options or new completion APIs.

## Verification

All builds and tests acquired a machine heavy-work slot. Core packages were
seeded locally and verified offline. Builds used locked restore, Release
configuration and the installed SDK allowed by `global.json`.

- Baseline: one complete `GeneralWorkflowTests` run, 103 passed, zero failed or
  skipped. The CI failure was not reproduced locally before the fix; its exact
  exception and parameter combination above come from the original CI log.
- Fixed source: ten consecutive complete class runs, each 103 passed, zero
  failed or skipped (1,030 executions). The reported four-case theory executed
  40 times. Each invocation was a required repetition, not a failure retry.
- After those ten runs: Architecture tests, 584 passed, zero failed or skipped.
- UiSmoke and Architecture Release builds: zero warnings and zero errors.
- Scoped `dotnet format` whitespace verification and `git diff --check`: passed.
- Final scoped review: the helper awaits the task started by rendered field
  normalization; preparation does not rewrite the numeric input fields. No
  firmware byte, range, ordering, integrity, support or naming change.

Commands:

```text
dotnet build tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj -c Release -p:RestoreLockedMode=true -p:UseSharedCompilation=false -nologo -v minimal
dotnet test tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj -c Release --no-build --no-restore --filter FullyQualifiedName~NvtFwCombiner.UiSmoke.Tests.GeneralWorkflowTests
dotnet build tests/NvtFwCombiner.Architecture.Tests/NvtFwCombiner.Architecture.Tests.csproj -c Release -p:RestoreLockedMode=true -p:UseSharedCompilation=false -nologo -v minimal
dotnet test tests/NvtFwCombiner.Architecture.Tests/NvtFwCombiner.Architecture.Tests.csproj -c Release --no-build --no-restore
dotnet format tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj whitespace --verify-no-changes --no-restore --include tests/NvtFwCombiner.UiSmoke.Tests/MergeOutputLayoutTestHost.cs
```

TRX evidence is retained in the approved test area under `gm-flaky/baseline`
and `gm-flaky/fixed`, with a separate result file per invocation.

## Size and completion

Net non-empty `src` line change: 0. The shared helper adds one executable line
and one explanatory comment. This is the smallest change that drains binding
work before selecting its completion task; no abstraction or duplicate test is
needed, and no code was deleted. The bug record is the only other changed file.
