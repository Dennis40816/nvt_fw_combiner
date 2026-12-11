# BUG-20261211-n100-review-role-folder-ban: Specialized reviewer reads a skill despite the run-specific folder ban

Status: open
Severity: P2
Found: 2026-12-11, Codex primary, during local N-100 independent review at detached c0c95735f
Where: Specialized reviewer runtime dispatch
Observed: The owner prohibited reading any skill or agent configuration folders for this run. The dispatch repeated those restrictions, but the specialized reviewer reported reading .agents/skills/nfc-review/SKILL.md because its built-in role instructions required it. Primary immediately interrupted the reviewer and disclosed the violation. No completed independent verdict is claimed from that attempt.
Expected: A runtime selected for this run can perform the authorized read-only review without accessing the prohibited folders.
Evidence: The reviewer's explicit disclosure in the session mailbox and the subsequent interruption. The final review uses an ordinary agent with an explicit read-only envelope and the same folder ban; its actual evidence is recorded in the local report.
Owner: unassigned; coordinator
Resolution: No role, skill, or permission configuration edited. The access already happened and cannot be undone; it is a recorded run-limit violation, not a successful privacy check.
