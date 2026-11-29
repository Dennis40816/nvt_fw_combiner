# BUG-20261130-ici-p2-integrity-reason: shared reason denies declared recalculation

Status: fixed
Severity: P3
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `profiles/ic-files/parts/*.facts.yaml`, `header-crc` records.
Observed: A Standard Merge preservation sentence is reused by CtrlRAM layouts with recalculate-and-write stages.
Expected: Unknown coverage/algorithm must not deny a separately declared stage's contract.
Evidence: Inspected all nine shared records and the built-in stage dispositions; final logical-output regression also checks consistent reasons.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: Replaced the misleading sentence consistently, retaining all existing fixed-layout ranges and stage contracts.
