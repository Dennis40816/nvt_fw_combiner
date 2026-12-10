# BUG-20261210-ovl951o-retained-layout-size-inventory: NT51951 lists a retired fixed layout capacity

Status: fixed in `17e3a3f59` (local branch, not integrated)
Severity: P1
Found: 2026-12-10, Codex, on `91ff2bf5f` during the required IC-file gate
Where: `profiles/ic-files/ic/nt51951.yaml:sizes`; `scripts/check_ic_files.py:declaration_usage_checks`
Observed: `check_ic_files.py` exits 1 with `IC sizes differ from fixed layout sizes: ic/nt51951.yaml`. The declared sizes include `0x40000`, while the retained fixed layouts have only `0x37000`, `0x80000` and `0x100000`. The `ovl951o-py2` run has 1053 passed and 8 failed: five unused-declaration negative controls are masked by this earlier error, and three repository/isolated-clone gates fail directly.
Expected: exact size declarations and retained layouts agree without weakening equality or admitting a retired Standard route. The 2026-12-09 decision retains only the NT51951 512k Standard template; expected DP lengths remain a separate declaration.
Evidence: final `ovl951o-py2-check.txt` and `ovl951o-py2-pytest.txt` test-area logs. No trunk `39b8a9117` run was executed, so this is not claimed as pre-existing.
Owner: host, `feature/1.3.0/nt51951-overlay-sm`
Resolution: fixed by `17e3a3f59`. `ic/nt51951.yaml` declares `0x37000`, `0x80000` and `0x100000`, and the IC lock is regenerated. Two new-map feature rows drop their retired Standard selections, and the NT51951 footer row selects the retained 512k LDC binding. The checker stays exact: `check_ic_files.py` ends with RESULT: PASS, and the negative controls run again. The publication pins are regenerated in the next pin commit.
