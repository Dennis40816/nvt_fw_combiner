# BUG-20261130-ici-p2-stale-state: workstream omits host verification

Status: fixed
Severity: P3
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `docs/handoff/1.3.0/WS-IC-FILES-IN.md`, first correction checkpoint.
Observed: State still says local/uncommitted with no pytest claim after host commit and verification.
Expected: Record the host's results on the exact source separately from subsequent local patches.
Evidence: Owner-provided host evidence on `18d86ab3b`: fmt check, both checker engines, 101 pytest cases and structure gate all passed.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: Corrected the state, evidence and eight-AB-layout wording; earlier import history remains dated history.
