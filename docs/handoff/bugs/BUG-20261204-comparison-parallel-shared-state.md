# BUG-20261204-comparison-parallel-shared-state: isolate comparison publications and bound test concurrency

Status: fixing
Severity: P2
Found: 2026-12-04, Codex primary runtime, while preparing comparison parallelism at feature/1.3.0/ic-cmpsplit@1046a667d8f539b8773cb7ecef73e3d9f2aa287e
Where: IcRuleRouteComparisonTests.AbRefresh.cs, IcRuleRouteComparisonTests.EventBufferObservation.cs, IcRuleRouteComparisonTests.AbFormatReport.cs, IcRuleRouteComparisonTests.ParallelGroups.cs, and IcRuleRouteComparisonTests.CtrlRamHost.Evidence.cs.
Observed: reload tests shared cached public hosts and replaced other tests' catalog resolution tokens. The optional dump directory mapped distinct cases to the same filenames. The first full parallel run also exceeded the production process runner's eight-invocation capacity and let paired AB reports observe different configuration generations.
Expected: comparison scheduling stays within production capacity; tests that require exact publication generations own their hosts; independent captures own separate output files.
Evidence: cmpsplit-pin1 ran 5760 rows: 5749 passed and 11 failed. Nine failures reported external-tool.process.cleanup-capacity; AbFormatReportExecutionMatchesV2Async reported configuration generations 57 versus 62; one separate mechanical move error changed the expected output-digest path and was restored to its original literal. Test wall time was 50.2584 minutes. No firmware assertion or row was removed.
Owner: cmpsplit lane, feature/1.3.0/ic-cmpsplit.
Resolution: reload and exact-generation report tests now reuse the existing uncached host factory; optional captures receive unique leaf directories; xUnit is limited to four workers. The production capacity guard is unchanged. These final corrections require host validation: the owner's four-run allowance is exhausted. The earlier build and complete Architecture run passed, but they precede these final corrections.
