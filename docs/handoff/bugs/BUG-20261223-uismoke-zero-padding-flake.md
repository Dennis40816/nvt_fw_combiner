# BUG-20261223-uismoke-zero-padding-flake: a Merge test could assert Build before startup had finished

Status: fixed
Severity: P3 (test race; no product failure is known)
Found: 2026-12-23, Claude Code Core session (Claude Sonnet 5.6), from pull request run `51182245969`
(job `158079790825`, shard `dotnet / test (ui-part1)`) for `2f82bff7` on `feature/1.3.x/n71-bootstrap-cleanup-clock`
Where: `NvtFwCombiner.UiSmoke.Tests.CustomizedMergeMappingTests.ZeroPaddingKeepsTheExistingCheckAndRealEditsRestartIt`,
`tests/NvtFwCombiner.UiSmoke.Tests/MergeOutputLayoutTestHost.cs`
Observed: attempt 1 failed and the retry passed. The CI run's own failing line is unknown: a first run removes each
result's message and stack trace (`scrub_ci_test_output` in `scripts/verify.py`).
Expected: the case passes on the first attempt.
Evidence: on the local Windows host, Release:

- the case alone, repeated 60 times in one test process, passed;
- on two CPU cores together with other UI test classes, one of 121 runs failed at
  `Assert.True(host.Shell.Merge.CanBuildMerge)`;
- with the startup diagnostics refresh held back, the loaded page reported a completed check, a refresh in
  progress and Build unavailable; after releasing the refresh and awaiting startup, Build was available.

Cause: Build is paused on purpose while diagnostics refresh. `MergeOutputLayoutTestHost.CreateAsync` waited only
for report history, so the later startup stages could still be running when a case read Build availability.
Owner: Core session, `feature/1.3.x/n71-bootstrap-cleanup-clock`
Resolution: fixed in `f980cd35d`. The host now also awaits the window's startup work before it returns the page. No
assertion changed and no retry was added. With the fix, the UI smoke project passed 3440 of 3440 in one local run.
