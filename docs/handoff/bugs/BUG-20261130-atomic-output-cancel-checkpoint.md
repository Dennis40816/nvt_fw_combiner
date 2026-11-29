# BUG-20261130-atomic-output-cancel-checkpoint: Missing cancellation checkpoint before output rename

Status: fixing (local patch; unverified)
Severity: P2
Found: 2026-11-30, Codex primary session, while preparing the staged RuleRun publication boundary at feature/1.3.0/g2-run@196a2abd672ed96ff9684cd8a5723d3ca0c501f7
Where: src/NvtFwCombiner.Infrastructure/Files/AtomicFileCompositionOutputWriter.cs, immediately before File.Move
Observed: the writer checked cancellation through asynchronous write/flush but did not check again before the irreversible rename. This is a source-inspected window, not a reproduced timing failure.
Expected: a cancellation already observed before the commit decision must leave the destination untouched. A completed commit must still return its receipt even if cancellation arrives later.
Evidence: one explicit ThrowIfCancellationRequested checkpoint was added before File.Move. RuleRun service tests cover cancellation before publication and receipt retention after publication. Existing atomic-writer tests remain the host's narrow regression gate; no race timing test was invented.
Owner: nfc-g2-run primary implementation; host review/verification pending
Resolution: not marked fixed until the host builds and runs the affected checks. No dotnet or verifier ran in this lane.
