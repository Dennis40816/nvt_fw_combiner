# BUG-20261130-ab-manifest-crc-assertion-documentation: AB runtime CRC assertion is overstated

Status: open
Severity: P2
Found: 2026-11-30, Codex (configured model not exposed), during lane nfc-abfin2 at feature/1.3.0/abfin@636236e436d838c58a71ac23bf7452777779bdfd
Where: docs/architecture/nt51950-nt51951-ab-code-contract.md:88
Observed: The contract says C# independently calculates AB CRC and the host rejects a CRC disagreement. The manifest AB operation carries no output assertions. The manifest host checks package identity, staging integrity, output length and the allowed byte diff, but does not independently calculate this CRC. The independent CRC assertion is in the Golden regression tests.
Expected: The documented runtime assertions must agree with the actual compiled invocation and host. Adding a runtime CRC path needs separate authority; the current lane explicitly forbids new CRC code.
Evidence: V2CompositionPlanCompiler.OperationLowering.cs creates the AB invocation without output assertions; CompositionEngine.ExternalProcessors.cs validates only declared assertions; ExternalCombinerProcessor.cs validates the diff. AbMergeGoldenRegressionTests.cs owns the independent test assertion. The owner-supplied AB finalizer study section 1 already notes this discrepancy. No tool execution or byte-parity result is claimed here.
Owner: unassigned
Resolution: Open for the host to reconcile the documentation with accepted runtime authority. No product or contract fix is included in this lane.
