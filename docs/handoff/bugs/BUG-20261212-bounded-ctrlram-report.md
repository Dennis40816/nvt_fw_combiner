# BUG-20261212-bounded-ctrlram-report: Accepted bounded replacements gained an execution snapshot

Status: fixed
Severity: P2
Found: 2026-12-12, Codex GPT-6, during item 35 static comparison on
`feature/1.3.0/35-accepted-inspection` at local draft `aba2e3110`.
Where: `src/NvtFwCombiner.Application/Composition/CompositionRunService.Inputs.cs`, input summary construction.
Observed: The draft projected an execution snapshot for every accepted inspection.
A bounded CtrlRAM replacement has an inspected prefix even when the run report
does not declare a snapshot for its length policy.
Expected: Preserve the input report shape from `8d6f39fe9` for the bounded
replacement in `nt51926-fw200-single-auto-prj-597-20260718`.
Evidence: The original `TryCreateExecutionSnapshotSummary` admitted only exact
length, resolved capacity and source-view coverage. The runtime reference
compiler retains the bounded length requirement for the replacement.
Owner: Codex, `feature/1.3.0/35-accepted-inspection`
Resolution: Fixed in `8ccf01cb7`. `ReportsExecutionSnapshot` keeps report eligibility
separate from inspection reuse. `CtrlRamReplaceAcceptedSessionSharesOnePathAcrossLogicalSlots`
now checks that the replacement snapshot remains absent. Execution is pending CI.
