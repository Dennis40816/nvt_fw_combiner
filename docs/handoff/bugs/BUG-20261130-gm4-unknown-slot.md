# BUG-20261130-gm4-unknown-slot: Unknown General Merge CLI slot bindings are ignored

Status: fixing
Severity: P2
Found: 2026-11-30, Codex, during nfc-gm4cli at feature/1.3.0/gm4-cli@eba9fdeceb3ed21ea0e60946fc6ba51786bb1a5f
Where: src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralMergeDraftLoader.cs, Parse
Observed: By inspection, an extra --slot id is never compared with the admitted Parent and rule slot namespace.
Expected: Usage error 64 naming the unknown id, per GM4-14; no file inspection or execution.
Evidence: GeneralMergeRuleRejectsUnknownSlotBinding; test execution is reserved for the host.
Owner: nfc-gm4cli, feature/1.3.0/gm4-cli
Resolution: Local patch validates supplied ids in the existing loader; host build, tests, and review remain pending.
