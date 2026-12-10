# BUG-20261210-retirement-ui-repair-fixtures: UI fixtures mixed retired-input facts and fresh file selection

Status: fixed
Severity: P2
Found: 2026-12-10, primary Codex runtime, while executing the approved retirement gate.
Where: `ShellNavigationSystemTests.EventBufferFormat.cs`.
Observed: `desay4-fix1` passed 858 Bootstrap tests and 198 UI tests; two UI cases failed. The delayed-refresh test expected a TPA version even when the retired input had no such published fact. The recovery test deleted both paths to prove configuration-only reuse, then selected a new TPA file while its peer path was still deleted; that action correctly starts a new inspection batch.
Expected: A pending refresh preserves the previously published TPA versions. Configuration repair uses captured bytes, while a new file selection reads its fresh batch from valid paths.
Owner search: `ReapplyAbMergeConfigurationAsync`, `SetSlotFileAsync`, `RefreshSelectedMergeFirmwareInspectionsAsync` in existing Presentation owners (read only); reuse their current behavior.
Disposition: reuse. No Presentation or production behavior changes.
Resolution: Compare pending versions against the captured pre-refresh versions, including an empty failed-input projection. Restore the unchanged peer from its captured bytes before selecting the repaired input; retain all configuration, typed rejection, accepted-byte, generation and stale-publication assertions.
Fixed in: `7568c8fef`.
Evidence: `desay4-ui1` passed all 7 delayed-refresh and invalid-configuration repair cases; format and build exited 0.
