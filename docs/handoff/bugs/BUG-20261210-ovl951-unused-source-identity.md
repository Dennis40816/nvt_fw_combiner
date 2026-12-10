# BUG-20261210-ovl951-unused-source-identity: check_ic_files rejects the retired NT51950/NT51951 Standard source identities

Status: fixed
Severity: P2 (an IC-file checker and its script tests fail on PR-A)
Found: 2026-12-10, PC-NFC (Claude Opus 5.5), while classifying the PR-A wide gate, at `feature/1.3.0/nt51951-overlay-sm`@`f1da9d95e`
Where: `scripts/check_ic_files.py:322-327`; the reference inventory `scripts/ic_files_structure_refs.json` (`sourceIdentities`) and `scripts/ic_files_routes.json`
Observed: `python scripts/check_ic_files.py` stops with `Unused source identity: nt51950-standard-merge-dp-perspective@nt51950-standard-merge-1024k, nt51950-standard-merge-dp-perspective@nt51950-standard-merge-512k, nt51951-standard-merge-dp-perspective@nt51951-standard-merge-1024k, nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k`.
Expected: remove exactly the four owner-retired source identities and canonical inventory rows, preserving exact set/count checks and frozen evidence.
Evidence: ovl951n invokes the original `validate_identity_aliases` over all 75 IC documents: 65 aliases, no unused source identity. The route-declaration regression passes 114 tests, including missing/extra/duplicate rejection, exactly 90 canonical IDs and 128 coverage rows. The full checker remains stopped by the separate disclosure bug; this is not a full IC gate pass.
Owner: Codex, `feature/1.3.0/nt51951-overlay-sm`
Resolution: fixed in `c9772eb9c5f8b1c12b905e41e95acc451a776613`. Kept ovl951m's four source-identity removals, removed the corresponding four canonical rows and four dangling combination rows, changed only their derived exact counts, and migrated retired-layout/LDC-warning test assumptions to the accepted 2026-12-09 contract. Frozen V2's 94 routes and the 38 `expectedRouteIds` remain unchanged. No range, exemption, firmware bytes or expected output hash changed.
