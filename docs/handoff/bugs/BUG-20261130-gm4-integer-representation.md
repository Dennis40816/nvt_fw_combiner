# BUG-20261130-gm4-integer-representation: Schema-valid decimal integer spellings escape Saved Rule admission

Status: fixing
Severity: P2
Found: 2026-11-30, Codex, during nfc-gm4cli at feature/1.3.0/gm4-cli@eba9fdeceb3ed21ea0e60946fc6ba51786bb1a5f
Where: src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.cs, initializer and target offset reads
Observed: By inspection, JSON Schema accepts integer-valued 1.0 while GetInt64/GetInt32 can throw FormatException for the initializer or General Replace target offset.
Expected: Typed refusal at the existing Saved Rule admission boundary, per the GM4-12 task and src/AGENTS.md.
Evidence: GeneralMergeRuleRejectsDecimalIntegerFields covers all seven integer fields; GeneralReplaceRuleRejectsDecimalTargetOffsetWithTypedIssue covers the shared Replace path. Tests have not run.
Owner: nfc-gm4cli, feature/1.3.0/gm4-cli
Resolution: Local patch uses TryGet integer readers and existing issue codes; host build, tests, and review remain pending.
