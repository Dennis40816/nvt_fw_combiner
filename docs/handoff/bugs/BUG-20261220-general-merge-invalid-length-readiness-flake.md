# BUG-20261220-general-merge-invalid-length-readiness-flake: merge readiness is false once after the length is corrected

Status: open
Severity: P3
Found: 2026-12-20, Claude Sonnet 5.5 session (PC-Board) reading CI logs of pull request 1200 at `c980eb74afff4589162ce4b91a572faddbc65f87`
Where: `NvtFwCombiner.UiSmoke.Tests.GeneralWorkflowTests.GeneralMergeInvalidLengthShowsVisibleDiagnosis` in `tests/NvtFwCombiner.UiSmoke.Tests/GeneralWorkflowTests.ScenarioAcceptance4.cs`, data row `length: "0x8000000000000000"`
Observed: in workflow run 50538494365 (job `dotnet / build-test`) attempt 1 of the row failed at `GeneralWorkflowTests.ScenarioAcceptance4.cs:46`, the last assertion `Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus)`. The failure message was the readiness status text `Customized Merge maps 1 source BIN file(s) into a blank output.` (it starts with the fixture IC id). The retry passed, so the CI gate asks for this record.
Expected: after the test sets `mapping.Length = "0x4"` and awaits `host.SettleAsync()`, the authoring issue is cleared and `CanBuildMerge` is true.
Evidence: pull request 1200 changes only test files of `NvtFwCombiner.Bootstrap.Tests`. It touches no file of `NvtFwCombiner.UiSmoke.Tests` and no `src` file, so the change did not cause this failure. Only this one row of the theory failed. The other rows (`"0"`, `"0x"`) of the same method passed.
Owner: unassigned. The pull request author did not change this test.
Resolution: none yet. Candidate area, not confirmed: `SettleAsync` returns before the merge readiness status is recomputed after the second length change, so the status still shows the previous blank-output state for one pass. If this recurs, record the pull request, the run and the row here, then check what `SettleAsync` waits for.
