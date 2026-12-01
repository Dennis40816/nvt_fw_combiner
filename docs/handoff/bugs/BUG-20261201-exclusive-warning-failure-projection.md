# BUG-20261201-exclusive-warning-failure-projection: Overlap warnings can mask terminal errors

Status: fixing
Severity: P2
Found: 2026-12-01, Codex primary (runtime model identity not exposed), during nfc-mr1warn at `971b608682aa50b340d1c0d8b33fedda4fdc0862`.
Where: `RuleRunApplicationStages.ExclusiveMerge.cs` and `RuleRunApplicationStages.Scripts.cs`.
Observed: Inspection shows first-overlap selection would choose an earlier equal-value warning over a later error once the new warning exists. The script path separately selects a payload even after a successful mapping followed by script failure.
Expected: Only an error supplies the terminal failure code/payload, per ADR 0089's 2026-12-01 amendment. Successful warnings remain in the existing issue list.
Evidence: Local changes filter severity in `ProjectExecutionFailure`, reuse that owner from scripts, and add `EqualOverlapWarningCannotHideDifferentValueFailure` plus a zero-copy architecture ratchet with a negative control. Tests have not run.
Owner: nfc-mr1warn.
Resolution: Local correction only; host compilation, behavioral tests and review remain required.
