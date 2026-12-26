# BUG-20261226-dummy-dp-fill-notice: Custom fill suppresses the Dummy DP notice

Status: fixed locally, execution pending
Severity: P2
Found: 2026-12-26, Codex, confirming the reported case on feature/1.3.x/report-dp-length@f61a09b32651
Where: CompiledOutputNameResolver.IssueCauses.cs:15-18
Observed: A custom fill changes the parser ID and suppresses the informational issue.
Expected: One Dummy DP notice names the session fill per SPEC.md section 10.5 and ADR 0036.
Evidence: ReadDpToken records the compiled fill and leaves the generated DP source ID empty. CreateIssueCauses checks only the default parser ID.
Owner: Codex, feature/1.3.x/report-dp-length
Resolution: Reuse ReadDpToken's source identity and the compiled initializer. DummyBuildUsesSessionFillOutsideTpRanges checks the saved notice and output bytes. Execution pending in the caller's test slot.
