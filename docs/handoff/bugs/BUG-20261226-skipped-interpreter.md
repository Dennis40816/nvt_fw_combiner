# BUG-20261226-skipped-interpreter: A saved skip can block Build when the interpreter is missing

Status: fixing
Severity: P2
Found: 2026-12-26, Codex (GPT-6), checking the supplied finding at feature/1.3.x/script-report-parity@f61a09b32651
Where: MergePresentationViewModel.Execution.cs and UserScriptRunPreparation.cs
Observed: The window submits an empty skip list before it opens Build settings.
Expected: Check interpreter availability only for scripts selected to run. See docs/contracts/saved-composition-rule-v3.md.
Evidence: Static comparison of the paths above. Regression coverage in SavedSkipAllowsBuildWithoutTheInterpreter and RunNeedsAnInterpreterOnlyWhenTheGlobalRuns.
Owner: Codex, feature/1.3.x/script-report-parity
Resolution: Local patch awaiting the reserved test slot.
