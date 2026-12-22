# BUG-20261211-configured-interpreter-missing-recovery: missing configured interpreter bypasses Settings recovery

Status: fixed
Severity: P2
Found: 2026-12-11, primary Codex runtime, while reproducing human test item 37 at `feature/1.3.0/ui-interp-missing`@`c279ae1c5730eaf6ac705b484e69dcaa70cd58b0`
Where: `src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptInterpreterResolver.Catalog.cs`, `ReadKnownAsync`
Observed: Saving a nonexistent interpreter path succeeds, but the catalog silently omits that interpreter and reports Ready; the existing not-found recovery action is hidden.
Expected: Human test item 37 requires an interpreter-not-found message and a way to fix the configured path.
Evidence: `interp-missing-before-capture`: four real-catalog capture cases passed and both `MissingConfiguredInterpreterKeepsRecoveryAvailable` cases failed after the save; production source was unchanged.
Owner: primary Codex runtime, `feature/1.3.0/ui-interp-missing`
Resolution: Fixed in the local uncommitted patch: the resolver returns the existing typed failure for a configured path that cannot be resolved; settings saving remains independent. After-fix Architecture passed 702/702, Infrastructure passed 96/96, and both real-catalog regression cases and all four capture cases passed. UiSmoke had one unrelated-path startup timeout (recorded separately). After archiving/removing the temporary capture file and unsetting visual output, `interp-missing-final` passed format, build, Architecture 702/702 and ScriptSettingsTests 68/68, including both real-catalog regression cases. No commit or integration is claimed.

## Local admission and review scope

- Risk: R1, bounded interpreter discovery correction in Infrastructure; no firmware bytes, ranges, order, integrity, support, schema or public API changes.
- Existing owner: `UserScriptInterpreterResolver.ReadKnownAsync`, called by `UserScriptCatalog.ReadUnderLockAsync`; the catalog maps `StoreException` to `UserScriptCatalogResult.Refused`.
- Presentation reuse: `ScriptSettingsViewModel.CanRecoverInterpreter`, `ScriptInterpretersViewModel` and the existing Scripts/Interpreters pages render the existing `InterpreterNotFound` failure and recovery controls.
- Searched: `rg -n 'InterpreterNotFound|InterpreterRecoveryRemainsEditableUntilCatalogReady|class .*ScriptCatalog|NFC_VISUAL_OUTPUT_DIR' src tests` with forbidden directories excluded; focused reads of the resolver, catalog and Settings owners confirmed reuse. `rg -n 'CreateUserScriptCatalog|ReadInterpreterVersionAsync' src/NvtFwCombiner.Infrastructure` located the production catalog factory for tests.
- Disposition: extend-owner for configured-path failure reporting; reuse for catalog failure transport, UI recovery, bilingual text, production catalog factory and existing Settings test host.
- Duplication: copies added 0, copies removed 0. Concepts: interpreter resolution, typed missing-interpreter failure, recovery UI, localized messages and Settings host.
- Implementation owner: primary Codex runtime; owned changes are the resolver, the real-catalog UiSmoke regression, the changelog line and this record. Temporary capture source will be archived and removed from the worktree.
- Acceptance: persist the missing path, show the existing error with editable recovery controls, expose the Global scripts recovery action, and recover after clearing the path. Verify light/dark and English/Traditional Chinese screenshots.
- Narrow gate: owner-provided heavy-slot runner; UiSmoke `ScriptSettingsTests` and temporary captures, plus Architecture after the source change.
- Integration: local uncommitted patch on the supplied base. Commit, push, GitHub writes and integration are outside this run.

## Visual and capture evidence

- Before and after: the owner-requested `interp-missing/shots/before` and `interp-missing/shots/after` folders each contain all eight `interp-<page>-<theme>-<lang>.png` images. The before run preceded all production changes.
- All eight after images were inspected directly. Interpreters shows the existing error, saved missing Python path, enabled browse/clear controls and Save. Global scripts shows the existing error and the Interpreters recovery button. Both themes and languages are readable without clipping.
- The temporary `InterpreterMissingCaptureTests.cs` was copied to the owner-requested run folder and removed from the worktree. Archive SHA-256: `9bdb5d66f27851f8fecd7d340b16dfbdaa23e3aa515cba1955f44d56c4eb9870`.

## Run results and local source review

All build/test commands used the owner's `rx-narrow-selfdonor.ps1` entry point with `-Name ui-r6shots -Build -WorkTree -Minutes 30`. Every run obtained and released a heavy slot; the user-level test root and all three temporary-directory variables were set first. Logs are `<test area>/ui-r6shots/<tag>-*.txt`.

| Tag | Format/build | Architecture passed/failed | UiSmoke passed/failed | Infrastructure passed/failed |
| --- | --- | --- | --- | --- |
| `interp-missing-before` | Format passed; test-source build failed (unused results and missing namespace); no tests ran | — | 0/0, not run | — |
| `interp-missing-before-ready` | Format passed; temporary public test XML comments missing; no tests ran | — | 0/0, not run | — |
| `interp-missing-before-capture` | Passed | — | 4/2, expected real-catalog regression failures | — |
| `interp-missing-after` | Passed | 702/0 | 71/1, history startup timeout | 96/0 |
| `interp-missing-final` | Passed | 702/0 | 68/0 | Prior unchanged-source 96/0 reused |

The primary runtime reviewed the final resolver and regression source against the supplied base. The only production branch added reports `InterpreterNotFound` when an explicitly configured candidate is unresolved; automatic discovery still skips absent candidates. The existing catalog exception mapping, settings-save receipts, UI commands and bilingual messages are reused. The real-catalog regression proves persistence, the visible error, editable controls, keyboard recovery navigation and successful clear/save for Python and PowerShell. No open correctness finding remains in this patch. This is a local source review, not an independent committed-head review or integration approval.
