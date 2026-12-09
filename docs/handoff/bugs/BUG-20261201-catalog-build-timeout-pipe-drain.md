# BUG-20261201-catalog-build-timeout-pipe-drain: SDK timeout can block on inherited pipes

Status: fixing
Severity: P2
Found: 2026-12-01, Codex primary runtime (exact model not exposed), while implementing
`nfc-hqshort`, at `feature/1.3.0/hq-shard-time@5204e29bc8acc2eda10743d2925066f1359bb69a`.
Where: `tests/scripts/test_prebuilt_profile_catalog_build.py:23` (`run_command` and its SDK callers).
Observed: The owner reports two 900-second h-q shard timeouts on 2026-11-30,
inside this module. All three call sites capture pipes. The installed Python's
`subprocess.run` Windows timeout branch kills only the root, then calls
`process.communicate()` without a timeout. An inherited writer can hold this
drain open beyond the requested deadline. This mechanism is confirmed by source
inspection; its responsibility for the two CI incidents remains probable.
Expected: Commands finish or report timeout with bounded process-tree cleanup and no pipe-EOF wait, per `tests/scripts/test_prebuilt_profile_catalog_build.py` (`CatalogCommandTests`).
Evidence: Baseline first-test and `invoke_task` calls lack all three build-server
controls. The lifecycle closure sets the two MSBuild controls but leaves shared
compilation enabled. Reusable nodes, an MSBuild server or compiler server can
outlive the root; the Exec shell and injected infinite-sleep generator can
also survive a root-only kill if their own timeout cleanup has not completed.
Owner: `nfc-hqshort` implementation; host owns SDK execution and integration.
Resolution: The local command helper writes separate output files inside the
test folder, sets the build-server controls and telemetry opt-out, and reuses
`scripts.verify` owned process boundaries, tree termination and deregistration.
Windows gets a suspended-start kill-on-close Job Object. The h-q follow-up
review found that closing it can return before descendants release their
output handles or current directory; the local follow-up now terminates the
same Job and polls `QueryInformationJobObject` until `ActiveProcesses` is zero
or the bounded termination deadline expires, before closing its handle.
Unix timeout cleanup uses the existing process group; normal-exit cleanup
does not add a Unix group-empty wait. Timeout failures retain command and output,
including a failure to confirm tree termination. At HEAD `14c644d95` plus the
uncommitted `nfc-hqfix` patch, 50 runs of `CatalogCommandTests` passed (200 test
executions, zero failures). Five targeted orchestration regressions passed via
AST selection without importing the unavailable repository-validator dependency.
The complete orchestration module and repository validator remain blocked by
missing `PyYAML`; SDK execution and host review are still pending.
No firmware bytes, profile facts, expected values, or workflow changes.
Follow-up 2026-12-01: successful CI runs of the h-q lane took 475 s to 893 s
against its 900 s limit, and pull requests 762, 764, 765 and 766 all reached
the limit inside this module. The lane was also too large. A first change moved
the files p and q to the r lane. That lane then failed, see below.

Second follow-up 2026-12-01: the first r lane run failed. The composite
publish reached its 240 s command timeout and the lane took 884 s. The helper
had also set `UseSharedCompilation=false`. A local measurement of the whole
module gave 456.7 s with that setting and 307.4 s without it, and the first
build took 95.2 s against 30.7 s. The helper no longer sets it. A compiler
server cannot hold a file capture open, and on Windows the job ends a server
that the command started. This replaces the compiler server part of the
Resolution above. The shard patterns are back to their former values. The
module is now `tests/scripts/test_runtime_prebuilt_profile_catalog_build.py`,
so it runs in the r lane and no longer shares a lane with the IC file tests.
Successful CI runs of the r lane took 245 s to 297 s before this module was
added. The lane names and the 900 s limit are unchanged. CI evidence is still
pending.

Follow-up 2026-12-09: the lifecycle test still gave restore/build and the
Core package fetch only 240 s, while composite publish already allowed 600 s.
This change applies named 600 s SDK-step and fetch budgets using PR 861's
precedent. This is headroom for a suspected loaded-runner
failure, not a reproduced restore/build timeout. The latest ten successful
integration runs and ten successful PR runs provide shard totals, not internal
step timings. Five command capture/tree-cleanup tests pass; the helper and its
termination contract are unchanged. Exact UI partition checks also pass (five
tests). SDK lifecycle verification remains pending because the pinned 10.0.301
SDK is absent on the development machine, so the hosted CI run is the first
lifecycle execution of this change.
