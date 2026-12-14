# BUG-20261213-general-tpsvn-capability: General accepts a foreign capability without slot statuses

Status: fixed
Severity: P2
Found: 2026-12-13, Codex GPT-6, tracing #969 CI on `feature/1.3.0/35-accepted-inspection` at `afcddec64`.
Where: `src/NvtFwCombiner.Application/Composition/CompositionIssueSnapshotProjector.TpSvn.cs:29`
Observed: The General empty result bypassed capability identity checks moved into `GetAcceptedCapability`.
Expected: ADR 0015 requires a matching exact capability even when General has no inspection publication.
Evidence: CI reported no exception in `GeneralWithoutSlotStatusesRejectsForeignExactCapability` with a foreign publication token.
Owner: Codex, `feature/1.3.0/35-accepted-inspection`
Resolution: The local patch shares the snapshot identity check with the no-status path. Fixed 2026-12-13 by PC-Worker1 in the commit that adds this file. Release build passes; Application tests 2555/2555 and Bootstrap AbCtrlRam tests 67/67 pass.
