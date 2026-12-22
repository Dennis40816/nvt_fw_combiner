# BUG-20261221-n118-static-fill-override: Static Standard Merge drops a non-default fill request

Status: fixed
Severity: P2
Found: 2026-12-21, Codex, while verifying N-118 at
feature/1.3.0/n118-fill-default@b6b425206ee271177b9a1011aedd038249e6311c
Where: CanonicalCapabilityCompiler; CanonicalCapabilityCatalog; IcBuiltInFirmwareSource.Runtime.MapCompilation
Observed: NT51923 standard-merge --fill 0x00 and --fill 90 retain FF in [0x3C000,0x3E000). Forwarding the request then reveals that static publication retention requires the original compilation instance.
Expected: The requested fill reaches the existing compiler and stays bound to the current reviewed publication. A reload must still invalidate its resolution token.
Evidence: artifacts/n118pins-bootstrap.log and artifacts/n118pins-measure2.log retain the failing runs.
Owner: Codex, feature/1.3.0/n118-fill-default
Resolution: Extend the existing static resolution through the IC compiler, retain the reviewed capability identity after template-plan admission, and retain current static compilations by that identity and token. Existing whole-output fill cases and 87 Application catalog/captured-compilation tests pass.
The final queued n118pins run passes 1298 Bootstrap tests (one skipped),
22 GoldenRegression tests and 494 Architecture Boundary tests. Local patch only.
