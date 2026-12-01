# BUG-20261201-ic-int-topology-expectation: Physical diagnostic test conflicts with explicit topology projection

Status: open
Severity: P2
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuntimePhysicalContextTests.cs; IcContractProjector.Memory.cs
Observed: StandardPhysicalContextUsesTheIcGeometryAndReceipt expects null but receives requested ic-count=1.
Expected: Diagnostic and product tests must agree on the declared topology contract.
Evidence: The merged projector equals a450b0195. It requires numeric topology and supplies the declared selected count. IcPhysicalContextProjectionTests.PhysicalProjectionRetainsDeclaredCountWithoutGuessing explicitly requires that behavior. The older Bootstrap assertion requires null; P1 declarations expose the contradiction.
Owner: IC integration host
Resolution: No projection or expected value changed. Owner must reconcile the obsolete diagnostic expectation with the accepted topology contract.
