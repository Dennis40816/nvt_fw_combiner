# BUG-20261216-customized-script-doc-route: Script protocol introduction contradicts Build activation

Status: fixed
Severity: P3
Found: 2026-12-16, independent default-role agent with inherited model, while reviewing feature/1.3.0/ui-scripts-run at 44b6aeaf2 plus local patch
Where: docs/user-scripts/README.md:3
Observed: The introduction still said no production route selects the protocol, while the next paragraph described the activated Customized Merge Build route.
Expected: The protocol introduction must agree with the owner-authorized first slice and the ui-ports contract.
Evidence: Independent final review identified the contradictory sentence; the final diff replaces it with the exact Build-only scope.
Owner: primary agent, feature/1.3.0/ui-scripts-run
Resolution: Fixed in the uncommitted local patch. Wording-only correction, reviewed by diff; no product behavior changed after the successful narrow checks.
