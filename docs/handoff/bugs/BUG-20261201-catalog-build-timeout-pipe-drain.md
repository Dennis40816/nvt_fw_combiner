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
the limit inside this module. The lane was also too large. The shard patterns
now give the h-q lane the files h to o and the r lane the files p to r, so the
SDK catalog builds no longer share a lane with the IC file tests. The lane names
and the 900 s limit are unchanged. CI evidence is still pending.
