# BUG-20261222-n131-read-notice-path: Visible read notices disclose the local directory

Status: fixed
Severity: P2
Found: 2026-12-22, Codex primary agent, owner-supplied review finding at feature/1.3.0/n131-local-read@01f312629.
Where: LocalStateSaveNoticeViewModel.DescribeFailure.
Observed: The visible read-failure message includes the full local path.
Expected: Show only the file name; retain the full path and raw error only in Debug hover detail.
Owner: Codex primary agent, feature/1.3.0/n131-local-read.
Admission: R1, extend-owner. DescribeFailure owns visible projection; FailureDetails owns Debug disclosure. Reuse Path.GetFileName and existing notice/tests. No concept copies added or removed. No firmware bytes, ranges, order, integrity, support, persistence format or HelpText binding changes.
Evidence: Existing bilingual regression extended to full paths: 2 failed before the production fix. Focused notice/startup/history run after fix: 59 passed, 0 failed, 0 skipped. Logs and TRX: test-area ui-n103/red-tests and finding-tests.
Resolution: DescribeFailure projects the file name. FailureDetails appends the original path and raw error when Debug is expanded. Scoped author review checked both languages, both persistence owners, Retry behavior, clearing, language changes and unchanged XAML. Independent integration review remains outstanding; no GitHub write is authorized. Full committed-head verification follows separately.
