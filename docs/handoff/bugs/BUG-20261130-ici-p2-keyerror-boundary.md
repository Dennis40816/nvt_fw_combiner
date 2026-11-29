# BUG-20261130-ici-p2-keyerror-boundary: formatter conceals internal lookup failures

Status: fixed
Severity: P3
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `scripts/ic_files.py:format_tree`.
Observed: Injected `KeyError('internal-index')` in `find_uses` becomes a configuration missing-key diagnostic at line 1.
Expected: Convert only required document-member lookups, naming their key and owning document; preserve internal exceptions.
Evidence: The fault-injection regression initially failed with the false diagnostic. Added a nested configuration missing-key regression. The original temp-dependent wait is historical: the prior p3 complete run passed 121 cases, and the current p4 report records its fresh scoped results.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: The correction present in the committed p4 base removes blanket KeyError catches and adds a narrowly scoped required-key accessor at configuration reads. No write precedes validation.

Current delivery status (2026-11-30): the prior correction is present at base `e913ff16556032fbdc01f4e5043c6bacf45ab293`. See [Current state](../1.3.0/WS-IC-FILES-IN.md#current-state-second-independent-review-corrections-2026-11-30) for the local p4 patch and its scoped gates; this does not claim host integration of p4.
