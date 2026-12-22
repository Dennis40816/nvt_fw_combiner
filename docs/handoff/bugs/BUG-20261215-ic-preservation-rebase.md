# BUG-20261215-ic-preservation-rebase: Native bank proof allowed reversed relocation

Status: fixed
Severity: P2
Found: 2026-12-15, Codex independent review (inherits parent), Task 53c local patch on feature/1.3.0/53-retire-v2@9bbf5b0162d5a715844f28d602139bb046862582
Where: scripts/ic_files_integrity.py, check_bank_rebases
Observed: The initial native rebase proof derived authority from the target but did not require in-place scalar endpoints and a positive local-to-image delta. Reversing endpoints and addend together could preserve the weak comparison.
Expected: The approved AB relocation is an in-place four-byte u32le transform with the exact declared positive bank delta.
Evidence: The scripts writer confirmed the missing guard. New intrinsic negative control "preservation reverse-delta" rejects the reversed endpoints/addend mutation; reviewfix.log reports all 46 controls passed.
Owner: Codex retire_scripts_data, feature/1.3.0/53-retire-v2
Resolution: Require identical from/to endpoints, four-byte u32le width, and the exact positive image-base minus local-base delta in the existing checker owner. Corrected before checker freeze; no product firmware bytes or expected output hashes changed.
