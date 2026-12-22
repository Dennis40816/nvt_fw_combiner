# BUG-20261211-ldcver-legacy-structure-comparison: LDC structure missing from frozen comparison inventory

Status: fixed
Severity: P2
Found: 2026-12-11, Codex primary, while reproducing PR 913 at feature/1.3.0/nt51951-ldc-version-stack@2c38dab1476585295c9503150aae6174cba3c502.
Where: IcMetadataComparisonInventory and IcMetadataComparisonFixture.ConsumerPlan.
Observed: NT51951 Standard 512k/1024k and common AB 1024k expose ldc-version, absent from the independent frozen family JSON. Exact declaration and consumer comparisons fail.
Expected: Declare the exact three layout differences and compare all retained legacy structures, preserving independent LDC behavior tests.
Evidence: ldcver6 reproduce selected metadata case failed; metadata selection subsequently passed all 589 cases, no failures/skips.
Owner: Codex primary, feature/1.3.0/nt51951-ldc-version-stack.
Resolution: Local uncommitted inventory pin 23 and exact map/structure consumer amendment; frozen JSON unchanged.
- Preserved behavior: 134 Bootstrap LDC/CLI/naming/report cases, 6 UiSmoke cases, 97 Application naming cases and 36 code-size cases pass, with no failures/skips.
