# BUG-20261204-ldcred-public-ldc-issue-loss: Public LDC refusal loses message and OperationId

Status: fixed (local patch; host review pending)
Severity: P2
Found: 2026-12-04, Codex primary runtime, feature/1.3.0/ic-ldcred@dc817e742113bbb83ae4681a2ba1cac7d2684357
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.MapCompilation.cs
Observed: MapBoundRuntimeStillRefusesExplicitLdcSelection compares a generic IC issue with V2's unknown-slot message and ldc-input OperationId. ldcred-pin2 still reproduced both differences after the initial incomplete correction.
Expected: Complete public issues equal the retained V2 route, including message, OperationId, severity and all remaining fields.
Evidence: ldcred-pin3 passes the existing regression and twelve AB LDC refusal rows. Complete Architecture: 655 passed. Bootstrap narrow selection: 153 passed, one unrelated investigation-only fingerprint failure.
Owner: IC integration host
Resolution: Reuse publication CompilationContract.OfferedSelectionGroupMemberSlotIds and extend the existing V2 input-selection owner with one shared unknown-slot issue projector. IC candidate validation also reuses it. ConceptOwnerRatchetTests prevents restoration of the removed inline unknown-slot predicate or another Profiles diagnostic copy. No successful plan or execution bytes changed by this refusal-only correction.
