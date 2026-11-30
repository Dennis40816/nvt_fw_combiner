# BUG-20261130-gm4-source-range-overflow: Saved Rule source range overflow escapes typed refusal

Status: fixing
Severity: P2
Found: 2026-11-30, Codex, during nfc-gm4cli at feature/1.3.0/gm4-cli@eba9fdeceb3ed21ea0e60946fc6ba51786bb1a5f
Where: src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralMergeDraftLoader.Values.cs, TryReadRange
Observed: By inspection, a source start at Int64.MaxValue with length 1 throws OverflowException outside the existing catch.
Expected: A typed saved-rule.range.overflow refusal, consistent with target ranges and ADR 0019 checked arithmetic.
Evidence: GeneralMergeRuleRejectsSourceRangeOverflowWithTypedIssue; test execution is reserved for the host.
Owner: nfc-gm4cli, feature/1.3.0/gm4-cli
Resolution: Local patch catches the same two range exceptions as the target reader; host build, tests, and review remain pending.
