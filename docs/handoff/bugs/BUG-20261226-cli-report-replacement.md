# BUG-20261226-cli-report-replacement: A stale report can accompany a successful exit

Status: fixed
Severity: P1
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 6 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/CliCompositionRunSupport.cs
Observed: A failed replacement of an existing report leaves the previous report and exit 0.
Expected: Return the incomplete delivery code for failed replacement and keep both files. See CLI parity finding 6.
Evidence: Static inspection at the base revision. CommittedBuildReportFailureKeepsTheEarlierReport.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by CommittedBuildReportFailureKeepsTheEarlierReport.
