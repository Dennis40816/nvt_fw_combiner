# BUG-20261129-a2-terminal-refusal-hidden-by-advisory: non-blocking advisory hides a terminal refusal

Status: fixed (in the A2 issue snapshot PR; host narrow tests pass)
Severity: P2
Found: 2026-11-29, independent Claude Opus static review; confirmed by primary Codex static inspection in lane `nfc-a2-fix2` at `feature/1.3.0/ui-a2-snapshot@9e0df39efb7f9787f5bc12bbfe72d7843a676a09`.
Where: `CompositionIssueSnapshotProjector.Project`; `ActiveSessionBuildBlockerResolver` publishes a non-blocking advisory as the input cause of a prerequisite refusal.
Observed: both pre-compilation and compiled session paths can refuse Build for a blocked selection prerequisite while snapshot correlation folds the refusal into a Warning occurrence, leaving no Error occurrence or group for the terminal refusal.
Expected: correlate a refusal only with one unambiguous Error occurrence. For an input cause, that finding must itself block Build. Otherwise retain a separate Capability Error using the unchanged refusal code, detail and readiness target. Keep the advisory's severity unchanged.
Evidence: static inspection of `CompositionIssueSnapshotTests.ReviewFixes.cs` and the projector/readiness owner paths; the old `BlockedSlotWithWarningAdvisoryKeepsBothOwnerSeverities` assertion encoded the defect. No test execution is authorized in this lane.
Owner: Codex primary, `feature/1.3.0/ui-a2-snapshot`.
Resolution: fixed in review fixes round 2 of the A2 issue snapshot PR. Host build, Application, Architecture, Bootstrap and UiSmoke narrow tests pass; an independent incremental review accepted it.
