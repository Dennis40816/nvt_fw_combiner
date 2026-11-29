# BUG-20261130-ici-p2-logical-unknown: logical outputs omit explicit unknown integrity

Status: fixed
Severity: P3
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `profiles/ic-files/ic/*.yaml`, layout `logical-output`.
Observed: Only NT51950 explicitly declares unknown header/CRC integrity for logical output.
Expected: All nine documents record unknown without claiming absent processing means none, or fixed-layout write locations apply to arbitrary logical output.
Evidence: The new all-document regression initially failed on a missing record; its final run passes.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: Local patch declares consistent inline `header-crc` unknown records with empty write locations and synchronizes the workstream sentence.
