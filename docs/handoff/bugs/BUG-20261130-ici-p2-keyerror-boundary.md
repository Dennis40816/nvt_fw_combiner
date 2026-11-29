# BUG-20261130-ici-p2-keyerror-boundary: formatter conceals internal lookup failures

Status: fixed
Severity: P3
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `scripts/ic_files.py:format_tree`.
Observed: Injected `KeyError('internal-index')` in `find_uses` becomes a configuration missing-key diagnostic at line 1.
Expected: Convert only required document-member lookups, naming their key and owning document; preserve internal exceptions.
Evidence: The fault-injection regression initially failed with the false diagnostic. Added a nested configuration missing-key regression; temp-dependent final execution awaits host or temp authorization.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: Local patch removes blanket KeyError catches and adds a narrowly scoped required-key accessor at configuration reads. No write precedes validation.
