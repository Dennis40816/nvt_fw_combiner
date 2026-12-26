# BUG-20261226-cli-self-test-summary: Version self-test lacks a partial verification warning

Status: fixed
Severity: P3
Found: 2026-12-26, Codex (GPT-6), confirming CLI parity finding 21 at feature/1.3.x/cli-result-parity@f61a09b32651
Where: src/NvtFwCombiner.Cli/CliApplication.VersionSelfTest.cs
Observed: A usable fallback conceals incomplete verification in the summary.
Expected: Keep the exit code and display verified sources and attention status. See CLI parity finding 21.
Evidence: Static inspection at the base revision. FallbackWarnsWithVerifiedSourceCount.
Owner: Codex, feature/1.3.x/cli-result-parity
Resolution: Fixed on feature/1.3.x/cli-result-parity. Covered by FallbackWarnsWithVerifiedSourceCount.
