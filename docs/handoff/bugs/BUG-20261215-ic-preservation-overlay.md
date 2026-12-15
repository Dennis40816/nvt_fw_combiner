# BUG-20261215-ic-preservation-overlay: Native preservation trace skipped overlay writers

Status: fixed
Severity: P2
Found: 2026-12-15, Codex independent review (inherits parent), Task 53c local patch on feature/1.3.0/53-retire-v2@9bbf5b0162d5a715844f28d602139bb046862582
Where: scripts/ic_files_integrity.py, _proof
Observed: The initial native checker rewrite allowed an overlay step without tracing its writes, so a later writer could be omitted from nonempty-header preservation proof.
Expected: Every surviving header byte must retain the declared immutable or processor origin; unsupported writer forms must refuse proof.
Evidence: The scripts writer reproduced the missing guard. New intrinsic negative control "preservation overlay" rejects the mutation; reviewfix.log reports 46 controls passed, including 4 dynamic and 8 preservation controls.
Owner: Codex retire_scripts_data, feature/1.3.0/53-retire-v2
Resolution: The existing proof owner now refuses overlay in the nonempty-header proof branch. Corrected before checker freeze; no product firmware bytes or expected output hashes changed.
