# BUG-20261129-a2-follow-pending-owner: projector overrides readiness pending classification

Status: fixing
Severity: P2
Found: 2026-11-29, owner-supplied independent Claude static review, confirmed by primary Codex in lane `nfc-a2-follow` at `feature/1.3.0/ui-a2-follow@692df6c2edd9bf3ca8ac5fae360ad3d962e393e4`.
Where: `CompositionIssueSnapshotProjector.Inputs.cs:AddInputs`; `CompositionIssueSnapshotProjector.Project`.
Observed: Checking creates InspectionRunning before readiness can publish RequiredInput; duplicate pending writes throw, replace or retain depending on source.
Expected: consume readiness's pending kind and apply one documented source precedence, per the owner's A2 follow-up item 1.
Evidence: static comparison with `CapabilityActionBlocker.PendingKind`; existing pending regression encodes the override.
Owner: Codex primary, `feature/1.3.0/ui-a2-follow`.
Resolution: local correction and regression details in `report-nfc-a2-follow.md`; host execution and independent review pending.
