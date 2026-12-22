# BUG-20261201-ic-int-topology-expectation: Physical diagnostic test conflicts with explicit topology projection

Status: fixing (local nfc-intfix2 patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuntimePhysicalContextTests.cs; IcContractProjector.Memory.cs
Observed: StandardPhysicalContextUsesTheIcGeometryAndReceipt expects null but receives requested ic-count=1.
Expected: Diagnostic and product tests must agree on the declared topology contract.
Evidence: The merged projector equals a450b0195. It requires numeric topology and supplies the declared selected count. IcPhysicalContextProjectionTests.PhysicalProjectionRetainsDeclaredCountWithoutGuessing explicitly requires that behavior. The older Bootstrap assertion requires null; P1 declarations expose the contradiction.
Owner: IC integration host
Resolution: No projection or expected value changed. Owner must reconcile the obsolete diagnostic expectation with the accepted topology contract.

## nfc-intfix2 local correction (2026-12-01)

V2 resolves the conflict in favor of preserving the caller request, including null: src/NvtFwCombiner.Domain/Firmware/FirmwareMapResolutionResult.cs:145 assigns TopologySelection = inputs.RequestedTopology; src/NvtFwCombiner.Infrastructure/Composition/BuiltInV2RegistrationRegistry.cs:673 passes requestedTopology: null for Standard Merge and :469 rejects explicit topology outside AB Merge. The raw IC projector previously manufactured Requested/ic-count from a declaration fact. The local nfc-intfix2 patch removes that synthesis, keeps all count/declaration/contradiction validation, and retains an exact count requirement only alongside an explicit request. The contradictory ProfileContract expectation is corrected; the Bootstrap null expectation remains. A new positive test retains the complete explicitly supplied request and its exact count requirement. Static/dynamic product projections still obtain canonical applicability from their resolved map owner.

Verification: based on 63771f7554462f16b07e8c9cff1873f02d8ed7de plus an uncommitted local patch. No dotnet, Git write or independent review was run. The Python validator did not start because the user-level NFC_TEST_AREA_ROOT declaration was absent. Host build, relevant tests and review remain mandatory; this record does not close the bug or certify parity.
