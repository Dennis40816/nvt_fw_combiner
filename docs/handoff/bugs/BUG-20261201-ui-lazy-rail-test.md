# BUG-20261201-ui-lazy-rail-test: Disclosure test queries an unmaterialized rail

Status: fixing
Severity: P2
Found: 2026-12-01, Codex (runtime model not exposed), during the owner-authorized UI lane, at 25a3d67af31c970f50d98670699965687ff4278e
Where: tests/NvtFwCombiner.UiSmoke.Tests/CapabilityDisclosureTests.cs
Observed: The Replace page is activated and immediately queried without a layout pass; the host reported no matching BuildActions part in both cases.
Expected: Inspect the realized shared rail while retaining live disclosure and localization assertions.
Evidence: WorkflowOutputNoticeUsesLiveLocalizedDisclosure calls ShowReplaceCommand immediately before BuildPart.
Owner: Codex, current task branch
Resolution: Uncommitted local patch only. Added the missing layout pass before querying Replace. Host execution pending.
