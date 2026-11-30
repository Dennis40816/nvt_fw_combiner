# BUG-20261130-ici-p3-cascade-checker: cascade NF omissions escape structural validation

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, implementing the owner-authorized remaining NF blocks at `feature/1.3.0/ici-p1@18d86ab3b` with the uncommitted p2 patch.
Where: `scripts/check_ic_files.py`, `tests/scripts/test_ic_files_structure.py`.
Observed: Existing checks admit fifteen missing NF blocks; p2's positive geometry regression covers only NT51932 and NT51951. Neither extra NF nor block order is compared across every cascade command.
Expected: All cascade commands match the accepted built-in catalog's NF membership, source and output geometry, and block order, allowing only the existing documented DiffDLM template expansion.
Evidence: Before data correction, expanded regressions report 4 failures and 2 passes. Final cascade selection passes 12 cases; both full pytest files pass 121 cases. Normal and forced-fallback checker each compare 58 command IDs / 96 instances / 44 NF blocks / 43 layouts and execute 26 negative controls. Missing merge NF and unexpected header-command NF fail with the specific catalog diagnostic.
Owner: primary Codex session, `feature/1.3.0/ici-p1`; host reviews.
Resolution: The correction present in the committed p4 base extends the existing checker, reads the accepted catalog directly, checks every NF-consuming layout, and checks complete order with ordered diff-write-N normalization. Negative regressions cover membership, order, source offset, length and target. The isolated no-site-packages clone includes the new catalog dependency. Initial numeric-parser misuse was caught, corrected and rerun before the final pass. No runtime firmware, catalog, DiffDLM workspace or expected byte change.

Current delivery status (2026-11-30): the prior correction is present at base `e913ff16556032fbdc01f4e5043c6bacf45ab293`. See [Current state](../1.3.0/WS-IC-FILES-IN.md#current-state-second-independent-review-corrections-2026-11-30) for the local p4 patch and its scoped gates; this does not claim host integration of p4.
