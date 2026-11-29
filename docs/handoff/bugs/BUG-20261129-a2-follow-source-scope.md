# BUG-20261129-a2-follow-source-scope: unscoped owner results enter a different snapshot

Status: fixed on `feature/1.3.0/ui-a2-follow`; merge pending
Severity: P2
Found: 2026-11-29, owner-supplied independent Claude static review, confirmed by primary Codex in lane `nfc-a2-follow` at `feature/1.3.0/ui-a2-follow@692df6c2edd9bf3ca8ac5fae360ad3d962e393e4`.
Where: `CompositionIssueSnapshotProjector.Project`, `AddGeneral`, `AddNaming`.
Observed: availability and General results have no scope check; naming checks only an optional admission summary.
Expected: require the result-acquisition scope and reject a foreign workflow, route, publication or revision, including naming without Admission, per the owner's A2 follow-up item 3.
Evidence: static public input/caller trace and A2 handoff's recorded limitation.
Owner: Codex primary, `feature/1.3.0/ui-a2-follow`.
Resolution: fixed. Host checks on the branch passed (Application 1903, Architecture 300, Bootstrap 154, UiSmoke 196, structure). An independent review accepted the change.
