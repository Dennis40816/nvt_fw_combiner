# BUG-20261211-heavy-queue-duplicate-number: Concurrent host jobs reuse one queue number

Status: open
Severity: P3
Found: 2026-12-11, Codex primary (configured model identifier not exposed), while verifying the local NT51951 AB LDC carry-forward at detached c0c95735f5582be7c2a35e3b5aa7477939a20e04.
Where: External host helper nfc-heavy-slot.ps1, Enter-NfcHeavySlot and Set-NfcQueueLine.
Observed: Two concurrent sanctioned jobs both acquired queue line 5030. Their slot locks were distinct and both were released, but the final queue contains a completed Python entry and a stale waiting entry with the same number; the whitespace job is missing from those entries.
Expected: Independent concurrent jobs retain separate queue identities and final states under the required heavy-work queue workflow.
Evidence: out/run-python.ps1 and out/run-format.ps1 both printed line=5030 at 13:55, with pc-heavy-work-3.lock and pc-heavy-work.lock respectively. Both printed RELEASED. Reading only queue entries starting with 5030 confirmed the duplicate and stale waiting state. Python tests passed and all seven whitespace checks passed.
Owner: unassigned, external host queue owner.
Resolution: Not fixed. The external helper is outside this worktree and this task's write authority. Subsequent heavy jobs in this session were queued sequentially. No slot ownership or test result was lost.
