# BUG-20261209-bootstrap-shard-job-limit-slow-runner: The bootstrap shard can exceed its 30-minute job on a slow runner

Status: open
Severity: P2
Found: 2026-12-09, Claude (claude-opus-5-5), while reading the cancelled pull request run 48296650635 at `feature/1.3.0/ci-scope@a94a7920000448167d6f65f00bd54b3979bbbe4f`.
Where: `.github/workflows/ci.yml` job `dotnet / test (bootstrap)` (`timeout-minutes: 30`), shard `bootstrap` of `NvtFwCombiner.Bootstrap.Tests`.
Observed: GitHub cancelled the job at 30.2 minutes. No test hung and none failed. The shard evidence (attempt 1) shows that all 4384 tests passed and 5 were skipped. The test run took 23 m 36 s (command 1492.6 s), after a 133 s build and a 40 s test listing. The cancel came during the final cleanup step. In the same run, the mirror job `testdata / nvt-testdata mirror (bootstrap)` ran the same tests on another runner in 15.5 minutes and passed.
Expected: The shard verifier stays inside its 25-minute budget and leaves five minutes of the job for setup, cleanup and upload, per `docs/ci/pull-request-ci.md` (retry admission). A slow runner must not turn a passing shard into a cancelled job.
Evidence: Earlier runs of the same shard took 15.4 to 19.4 minutes of verifier time on 1.3.0 and on other pull requests. The mirror run of the same shard took 28.3 minutes in run 48263491665. The slowest single test took 57 s. The sum of test durations was 5376 s. So the cause is runner speed with little headroom, not a hang and not this pull request: its diff does not change the shard list, the test filter or the tests in this shard.
Owner: unassigned, feature/1.3.0/ci-scope. CI shard sizing lives in `docs/ci/pull-request-ci.md`.
Resolution: Not fixed. The run is retried with all jobs. Two follow-ups need an owner decision because they change `.github/workflows`: split the bootstrap shard further, or raise its job limit with a matching verifier budget.
