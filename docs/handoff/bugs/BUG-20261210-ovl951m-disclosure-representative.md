# BUG-20261210-ovl951m-disclosure-representative: IC checker rejects the disclosure representative

Status: fixed
Severity: P2
Found: 2026-12-10, Codex, while running the ovl951m IC checker on the local patch based on `7cca8ceb85a1768fe412ec94700a640db2fdc0f8`
Where: `scripts/ic_files_disclosure.py:75-83`; `python scripts/check_ic_files.py`
Observed: after removing exactly the four owner-retired source identities, the checker exits 1 with `FAIL: Disclosure.ProfileSummaryDeclarations.Representative` before checking the route inventory.
Expected: the required IC-file gate passes without altering frozen V2 evidence or weakening comparison.
Evidence: ovl951n checker exits 1 in 2.3 seconds with the same failure. The exception frame identifies NT51951's Standard summary, selected layout `nt51951-standard-merge-512k`, whose source envelope declares template `nt51951-standard-merge-512k`. The unchanged checker compares it to `profiles/built-in/nt51950-nt51951-standard-merge/profiles/nt51951-standard-merge.json`, whose frozen `sourceEnvelopeBinding.layoutTemplateMapId` is `nt51951-standard-merge-256k`. The host reports that trunk `7225789b7` passes; this is branch-caused, not pre-existing.
Owner: host, `feature/1.3.0/nt51951-overlay-sm`
Resolution: fixed in `29221cf72` under the ovl951o host decision. The route inventory now records exactly four retired-template replacements. Disclosure compares the selected envelope template by equality with its one replacement, or with the unchanged V2 envelope template when no retirement applies. The negative test rejects the old NT51951 256k template, the retired 1024k template and the other IC's template with `Disclosure.ProfileSummaryDeclarations.Representative`. All disclosure tests pass in `ovl951o-py2` (1053 passed, 8 unrelated failures overall). Frozen V2 profile JSON and g.0 evidence remain unchanged. The original stop no longer applies; remaining gate defects have separate records.
