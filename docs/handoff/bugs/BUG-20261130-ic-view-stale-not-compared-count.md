# BUG-20261130-ic-view-stale-not-compared-count: Structural test contradicts its row summary

Status: open
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identifier not exposed), lane nfc-ic-view3 at feature/1.3.0/ic-view@139eb4f42.
Where: tests/scripts/test_ic_files_structure.py:539.
Observed: Both schema-engine cases require the summary to report 48 unpaired bindings, then assert 49 detailed rows; the checker emits 48.
Expected: The asserted detailed count must agree with the accepted binding inventory and summary.
Evidence: Untouched HEAD data reconstructed locally yields 84 bindings, 102 rule/layout pairs and 48 NOT COMPARED rows. Current focused run has 220 passed and these two failures.
Owner: host; the lane brief prohibits changing existing expected test values.
Resolution: Unchanged and reported for the host; no allowlist, skip or fabricated passing result.
