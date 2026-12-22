# BUG-20261130-nfc-switch2-ctrlram-access-widening: Eight single-chip IC bindings widen user-write access

Status: open
Severity: P1
Found: 2026-11-30, Codex primary session, owner-requested switch seam inspection at `feature/1.3.0/ic-wire@07967df65cff68c438e0e76ba6e2b899791dc057`.
Where: `profiles/ic-files/rules/ctrlram-replace.nt51926.yaml:53,105`, `ctrlram-replace.nt51950.yaml:53`, `ctrlram-replace.nt51951.yaml:53`.
Observed: The NT51926 FW1.4.1 and FW2.00 single-chip plans allow `diff-ctrlram` at both `0x3C000` and `0x40000` capacities. NT51950 FW2.00 single-chip plans allow it at `0x37000` and `0x40000`; NT51951 allows it at `0x37000` and `0x80000`. The corresponding built-in profile access rules do not authorize this user-mapping target. Physical-map `explicit-range` geometry does not grant profile-level user-write authority.
Expected: The source migration must retain the existing profile access contract unless the firmware owner explicitly changes that contract. Do not infer user-write admission from physical map geometry, skip these bindings, or add an exception list.
Evidence: `profiles/built-in/nt51926-ctrlram-replace-candidate/profiles/nt51926-ctrlram-replace-fw141-runtime-single.json:103-106` and `nt51926-ctrlram-replace-fw200-runtime-single.json:103-106` authorize normal, MP, VN and NF only. `profiles/built-in/nt51950-ctrlram-replace-candidate/profiles/nt51950-ctrlram-replace-fw200-single.json:101-103` and its NT51951 counterpart authorize NF, normal and VN only. `scripts/check_ic_files.py:1863` currently invokes `check_ctrlram_access` only for NT51925. This session inspected declarations; it did not execute the checker or firmware.
Owner: unassigned; host coordinates the IC-data and checker correction separately.
Resolution: Open. This lane keeps production on V2 and changes neither IC data nor the checker. This discrepancy blocks full source-switch parity; it does not affect the existing V2 production selection.
