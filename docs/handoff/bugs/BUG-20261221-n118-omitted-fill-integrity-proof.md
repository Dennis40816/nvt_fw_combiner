# BUG-20261221-n118-omitted-fill-integrity-proof: Integrity proof rejects an inherited blank fill

Status: fixed
Severity: P2
Found: 2026-12-21, Codex, while verifying N-118 at
feature/1.3.0/n118-fill-default@b6b425206ee271177b9a1011aedd038249e6311c
Where: scripts/ic_files_integrity.py
Observed: The real IC tree fails validate_links because Customized Merge requires an explicit FF initializer. Standard overlay proof also indexes the now-optional fill field.
Expected: N-118 omitted blank fill inherits FF. Existing integrity checks must interpret that declaration without changing writers, ranges or provenance.
Evidence: artifacts/n118pins-bootstrap.log and artifacts/n118pins-measure2.log retain the failing runs.
Owner: Codex, feature/1.3.0/n118-fill-default
Resolution: Use FF only when fill is omitted in the existing two checks. The region-hierarchy test now passes; all four requested Python files pass 150 tests.
The final queued n118pins run passes 1298 Bootstrap tests (one skipped),
22 GoldenRegression tests and 494 Architecture Boundary tests. Local patch only.
