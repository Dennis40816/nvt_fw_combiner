# BUG-20261130-vint-s0-region-identity-admission: S0 region aliases cannot pass the admitted identity inventory

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identifier not exposed), nfc-vint at feature/1.3.0/ic-view-int@d331c1353 merging 9668dfce5.
Where: tests/scripts/test_ic_files_write_constraints.py:58; scripts/check_ic_files.py:288.
Observed: The complete geometry regression cannot match the NT51925 FW141 cascade maps. The IC source declares gap-s0-header-offset00-to-1c and gap-s0-header-offset20-to-fc, while the canonical family declares gap-s0-header-00-to-1c and gap-s0-header-20-to-fc. All remaining geometry tuple values match. Both maps contain 34 regions.
Expected: The comparison must use admitted declaration identity aliases without changing geometry or weakening alias admission.
Evidence: The focused regression fails. Adding the two explicit previous/current pairs is rejected because the previous IDs are neither immutable source identities nor product view IDs. That experiment was reverted. The final ordinary and fallback checkers retain their original policy.
Owner: host; IC identity admission policy owner.
Resolution: Fixed on the integration branch. The structure reference inventory and the checker admit the canonical family region identities as alias sources. The FW1.4.1 cascade 256 KiB General Replace layout now references the S0 regions of its family map in place of one gap for 0x100-0x200. No expected byte or built-in declaration changed.
