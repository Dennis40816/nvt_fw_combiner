# BUG-20261129-a2-follow-fallback-source: capability fallback is attributed to Input

Status: fixing
Severity: P3
Found: 2026-11-29, owner-supplied independent Claude static review, confirmed by primary Codex in lane `nfc-a2-follow` at `feature/1.3.0/ui-a2-follow@692df6c2edd9bf3ca8ac5fae360ad3d962e393e4`.
Where: `ActiveSessionBuildBlockerResolver.Project`; `CapabilityActionReadinessResolver.AddInputBlockers`.
Observed: a compiled Error slot without an inspection/prerequisite code falls back to InputBlocked, then wraps that capability code in an Input cause.
Expected: retain the unchanged refusal and publish its fallback cause under Capability, per the owner's A2 follow-up item 2.
Evidence: static owner/caller trace; no execution authorized in this lane.
Owner: Codex primary, `feature/1.3.0/ui-a2-follow`.
Resolution: local correction and regression details in `report-nfc-a2-follow.md`; host execution and independent review pending.
