# BUG-20260930-selected-file-change-not-detected: a selected input file that changes on disk is not noticed before Build

Status: open (Application draft on `feature/1.3.0/selected-file-change`; accepted-contract clarification pending; Presentation open)
Severity: P2
Found: 2026-09-30, owner question "if a user loads a file and then changes its path, when does Verified reload?",
answered from code at `1.1.x`@`9d5783b4e` (v1.1.15 content); not reproduced in the running app.
Where: `src/NvtFwCombiner.Infrastructure/Files/FileContentSnapshotInspector.cs` (reads and hashes the file once),
`src/NvtFwCombiner.Application/Composition/AcceptedSessionCompositionExecution.cs` (`AcceptedArtifactReader` serves
the accepted bytes; the stale checks cover only a catalog reload and the external tool generation),
`src/NvtFwCombiner.Presentation.Avalonia/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection*.cs`
(re-inspection re-reads `slot.FilePath`).
Observed: NFC does not watch selected files. Selecting a file reads it into memory with its length and SHA-256;
Build and Preview use those bytes. A file renamed, moved, modified or deleted afterwards keeps showing Verified
with its old path, and Build uses the old content, until a re-inspection runs: another file selected in the same
workflow (the loaded Merge or Replace slots of that workflow are re-read), an IC, Number or mode change, the AB same-TP or dummy-DP switch, or a
catalog republication. A re-inspection of a missing path fails the slot; a replaced file is inspected again.
Expected: owner decision 203: when a selected file changes on disk, NFC shows a toast and unselects the file; the
check runs when Build starts (the path still resolves to the same length and SHA-256 as the accepted snapshot).
Owner decision 311 (2026-10-05) settles the rest: there is no continuous watcher and no polling (decision 229
stands); the per-run stamp refusal of R02-03 and the toast of R43 carry the reminder.
Evidence: the code paths above; no test covers a file changed after selection.
Owner: unassigned; `1.2.7` item R43 (decision 212).
Resolution: pending; do not mark the Application part fixed until the accepted-contract conflict below is resolved.

## 2026-11-29 local implementation checkpoint

The uncommitted Application/Bootstrap draft reuses `FileStamp` and
`ISelectedFileContentInspector` / `FileContentSnapshotInspector.IdentityOnly`.
For Standard Merge, AB Merge and CtrlRAM Replace Build, it checks each binding
before destination preparation and raises `CompositionPreRunRefusalException`
with ordered `input.artifact.content-snapshot-mismatch` or
`input.artifact.read-failed` issues carrying the binding identity. Successful
checks still execute immutable accepted bytes. Preview, General and
Presentation are unchanged; no build, test or `dotnet` command was run.

**Accepted-contract conflict; stopped for owner decision:** `SPEC.md:1566`
attributes "they cannot reopen paths" to the accepted 2026-08-09 inspection
ownership decision, including Build. The current task explicitly authorizes
amending ADR 0048/0049 for decisions 203/311 but also requires stopping any
additional accepted-decision conflict without choosing. The owner has been
asked whether to narrow this SPEC clause for the identity-only Build check.
SPEC, both ADRs and the conflicting existing Build test expectations remain
unchanged while that decision is pending. This draft is not integration-ready.

The fresh read-only R2 review used `codex/gpt-6-astra`, high effort, in
`/root/selected_file_review`. It found no new production/API correctness defect
by static inspection; the SPEC conflict and existing CtrlRAM bundle Build
success expectation remain open. Test execution and an exact-head review are
still required. The requested Traditional Chinese owner report is
[`report-nfc-src-change.md`](../../../report-nfc-src-change.md).

Presentation still catches the refusal in
`CompositionRunPresentationViewModel.cs:260`, publishes "Build blocked" /
"No output" and the exception message, and leaves the loaded report intact.
It does not clear the affected selections or show the requested toast; that
work remains with the Presentation session.
