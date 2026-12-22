# BUG-20261128-issue-snapshot-global-blocking-scope: workflow filtering can hide a global blocker

Status: fixed (in the A2 issue snapshot PR; host Application, Architecture, Bootstrap and UiSmoke narrow tests pass)
Severity: P2
Found: 2026-11-28, Codex primary static contract review, uncommitted PR 2 patch on `feature/1.3.0/ui-a2-snapshot` at base `dcba4fea79bb99afc4586b97f6e85038c19a9b73`.
Where: `CompositionIssueSnapshotProjector.AddSystem`; new `ActionableSystemDiagnostic.WorkflowId` field.
Observed: assigning a different workflow to a blocking diagnostic hides it in the projector, while unchanged `SystemInformationSnapshot.IsBuildBlocked` still treats every active Blocking diagnostic as global.
Expected: the accepted PR 2 task preserves existing Build decisions and keeps global blocking diagnostics visible. Only non-blocking advisory applicability may be narrowed by the new field.
Evidence: static comparison of the new workflow filter and the existing `IsBuildBlocked` predicate. Current production diagnostics publish no workflow filter; this concerns the newly exposed typed contract, without a runtime occurrence.
Owner: Codex primary, `feature/1.3.0/ui-a2-snapshot`.
Resolution: the local patch retains global blocking applicability in `ActionableSystemDiagnostic.AppliesToWorkflow`; the system-diagnostic theory includes a mismatched blocking workflow while preserving advisory filtering. Independent static re-review of C# snapshot `e6f9aa88c77afcd922774528e7230b01b1c504f8b01c176b2af414463fff4705` confirmed the correction, with a local `PASS-WITH-HUMAN-GATE` verdict. Host compilation and regression execution remain required; no test pass is claimed.
