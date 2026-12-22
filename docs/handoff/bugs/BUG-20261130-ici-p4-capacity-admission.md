# BUG-20261130-ici-p4-capacity-admission: IC capacity inventory admits missing and orphan sizes

Status: fixed
Severity: P1
Found: 2026-11-30, primary Codex session, correcting the second independent IC review at `feature/1.3.0/ici-p4@e913ff16556032fbdc01f4e5043c6bacf45ab293`.
Where: `profiles/ic-files/ic/nt51951.yaml`, `scripts/check_ic_files.py`.
Observed: NT51951 declares a 256K fixed layout but omits `0x40000` from its IC sizes. The checker does not enforce capacity inventory equality or compare declared input size lists against built-in exact-capacity routes.
Expected: Every fixed capacity is listed, every listed capacity has a fixed layout, and declared exact input size lists agree with the linked built-in profile/map.
Evidence: Nine-file missing/extra-size mutations and the exact-input mutation are covered in `test_ic_files_structure.py`. Both checker engines pass on the corrected data.
Owner: primary Codex session, `feature/1.3.0/ici-p4`; host reviews.
Resolution: Local p4 patch adds only the missing IC capacity and extends the existing checker. DP input sizes are unchanged. Absent source-envelope declarations are not silently interpreted as exact length; migration limits remain in the workstream Current state. Final scoped commands/results are in `report-nfc-ici-p4.md`; host integration remains pending.

Final local evidence: both complete pytest modules pass, 185 tests in 297.71 s; formatter/check and both checker modes pass on this local patch. Host integration remains pending.
