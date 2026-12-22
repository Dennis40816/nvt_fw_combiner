# BUG-20261130-vint-standard-binding-count: View regression still requires removed crossed bindings

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identifier not exposed), nfc-vint at feature/1.3.0/ic-view-int@d331c1353 merging 9668dfce5.
Where: tests/scripts/test_ic_files_write_constraints.py:86.
Observed: Both NT51917 and NT51927 cases require two Standard Merge bindings, but each IC now has one registered binding. Both cases fail before checking the selected member reason.
Expected: Regression coverage should follow the accepted registered binding inventory and still check the exact member-specific contract.
Evidence: The focused IC Python run reports 224 passed and 3 failed, including these two cases. Source commit e21a701e0 explicitly removes crossed bindings and their layouts. The same stale assertion remains in 9668dfce5. The integration side also has one binding per IC.
Owner: host; the lane brief forbids changing existing expected test values.
Resolution: Fixed on the integration branch. The regression follows the registered binding inventory and still checks the member contract. No crossed binding was restored.
