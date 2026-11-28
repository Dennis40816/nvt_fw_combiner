# BUG-20261129-a2-follow-dependency-group: distinct runtime failures share a group

Status: fixing
Severity: P3
Found: 2026-11-29, owner-supplied independent Claude static review (#718), confirmed by primary Codex in lane `nfc-a2-follow` at `feature/1.3.0/ui-a2-follow@692df6c2edd9bf3ca8ac5fae360ad3d962e393e4`.
Where: `CompositionIssueSnapshotProjector.Project` capability cause identity.
Observed: RuntimeDependencyIssueCode survives in blocker detail but is absent from the cause variant and resulting group key.
Expected: distinct dependency failure codes have distinct group identities while retaining the original detail, per the owner's A2 follow-up item 4.
Evidence: static trace from `CapabilityActionReadinessResolver.AddRuntimeBlockers` through occurrence GroupKey.
Owner: Codex primary, `feature/1.3.0/ui-a2-follow`.
Resolution: local correction and regression details in `report-nfc-a2-follow.md`; host execution and independent review pending.
