# BUG-20261222-inspection-finding-dup: keeping TP SVN observations repeated the input findings

Status: fixed on feature/1.3.0/inspection-finding-dup, not merged
Severity: P2
Found: 2026-12-22, static reading reported by another session, reproduced by a test at 0c2c1f3218a1832382e84fcfcdfa3b81d02289a4.
Where: `src/NvtFwCombiner.Application/Authoring/AuthoringInputSlotInspection.cs`, `WithTpSvnObservations`.
Observed: A slot status with no inspection and Error lifecycle listed the same `input.inspection.extension-not-accepted` finding twice after TP SVN observations were attached.
Expected: One finding.
Cause: `WithTpSvnObservations` passed the complete finding list back as pre-compilation findings, and the constructor created its own findings again.
Resolution: pass only the pre-compilation part of the list.
Evidence: `TpSvnInputInspectionTests.StandardTpExtensionErrorRetainsItsDisplayObservationWithoutAcceptingContent` asserts the single finding. It failed before the change.
