# BUG-20261212-accepted-inspection-read-count: Progress alone could miss a repeated capture

Status: fixed
Severity: P2
Found: 2026-12-12, Codex GPT-6 reviewer, during item 35 static review on
`feature/1.3.0/35-accepted-inspection` at local draft `aba2e3110`.
Where: `tests/NvtFwCombiner.Bootstrap.Tests/AbMergeGoldenRegressionTests.PublicHost.cs`,
`AcceptedInspectionReusePreservesInputFindings`.
Observed: The draft counted progress events. An extra capture during Preview
would leave the progress sequence unchanged.
Expected: Item 35 section 35.4 requires one physical DP read and one shared TP
read for the three logical inputs of `nt51950-ab-osd-d03t02-20260924`.
Evidence: `BuiltInFirmwareInspection.ContentRead.cs` reports progress once per
canonical identity and reads content through `ISelectedFileContentInspector`.
Owner: Codex, `feature/1.3.0/35-accepted-inspection`
Resolution: Fixed in `8ccf01cb7`. The test shares the existing delegating file
inspector between capture and Preview and checks both per-path counts after
execution. Windows processor-backed execution is pending CI.
