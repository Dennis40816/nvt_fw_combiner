# BUG-20261210-ovl951o-capacity-free-version-check: optional version anchors reject capacity-free inputs

Status: fixed
Severity: P1
Found: 2026-12-10, Codex, while running the required IC-file gates on the ovl951o local patch
Where: `scripts/ic_files_version_info.py:location`; retained Standard Merge test selectors
Observed: after the authorized disclosure migration, `check_ic_files.py` fails with `Version outside input length`. The checker treats the nonempty capacity-free input minimum as an upper bound for optional metadata anchors. The first Python gate records 939 passed, 122 failed and 32 setup errors; several selectors still name the four retired Standard layouts.
Expected: validate optional metadata against the declared template while retaining input-length checks for fixed-size inputs and all anchor-range checks. Negative controls must exercise retained layouts, per the 2026-12-09 retirement and capacity-free input decision.
Evidence: `ovl951o-py` logs; `Tree.validate_links()` passes all 166 rule/layout pairs after the bounded correction. Existing version-anchor tests exercise the retained layout without changing expected metadata values.
Owner: host, `feature/1.3.0/nt51951-overlay-sm`
Resolution: fixed in `29221cf72`. `ovl951o-py2` validates all 166 rule/layout pairs and records 1053 passing tests, including the existing positive and negative version-anchor cases. Eight separate declaration-size failures remain; see BUG-20261210-ovl951o-retained-layout-size-inventory. No expected metadata value or firmware byte changes.
