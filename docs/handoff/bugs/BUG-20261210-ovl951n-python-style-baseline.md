# BUG-20261210-ovl951n-python-style-baseline: touched IC checker files have an existing Ruff baseline failure

Status: open
Severity: P3
Found: 2026-12-10, Codex, while checking the ovl951n route-inventory correction
Where: `scripts/check_ic_files.py`, `scripts/ic_files_route_declarations.py`, `tests/scripts/test_ic_files_route_declarations.py`, `tests/scripts/test_ic_files_structure.py`
Observed: Ruff 0.15.20 format check rejects all four files. Lint reports E741 at `check_ic_files.py:1759` and F841 at `:1763`.
Expected: scoped Python format/lint checks pass, per `docs/governance/development-execution-workflow.md`.
Evidence: both the worktree check and checks of each file piped from `git show 7cca8ceb85a1768fe412ec94700a640db2fdc0f8:<path>` return the same failures. The two lint sites are outside the route-count change. This proves the style failures predate ovl951n; it does not classify the separate disclosure failure as pre-existing.
Owner: host
Resolution: none. No broad reformat or unrelated lint fix is included in the bounded inventory correction.
