# BUG-20261130-ici-p4-unused-declarations: unused inputs and obsolete fact-set names survive source cleanup

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, correcting the second independent IC review at `feature/1.3.0/ici-p4@e913ff16556032fbdc01f4e5043c6bacf45ab293`.
Where: `profiles/ic-files/ic/*.yaml`, `parts/*.facts.yaml`, `scripts/check_ic_files.py`.
Observed: 67 layouts select unused `diffdlm-input`; 17 select unused `reference`; 26 select unused `dp-input` records without sizes lists. Three shared input fact sets consequently remain selected. Fifteen live fact sets still have obsolete pre-diff-check names even though only active DiffDLM write slices remain in them.
Expected: Remove declarations without consumers, reject unused inputs/extents/private slices and fact sets without include selections, and retain live geometry.
Evidence: Six backing input records and 110 input selections are removed, reducing fact sets from 174 to 171. All 172 layout projections retain complete invocation geometry. All 197 resolved route selections compare equal after removing the dead inputs and allowing the separately authorized NT51951 IC size addition. The report includes the reproducible Git-base comparison script.
Owner: primary Codex session, `feature/1.3.0/ici-p4`; host reviews.
Resolution: Local p4 patch removes the unused declarations and renames the fifteen live fact sets to active-diff-write. No unused extent or private slice remains. Shared records remain live only through consumers in selecting layouts. DP input sizes and executable plans are unchanged. Final scoped gates are in `report-nfc-ici-p4.md`; integration remains pending.

Final local evidence: both complete pytest modules pass, 185 tests in 297.71 s; formatter/check and both checker modes pass on this local patch. Host integration remains pending.
