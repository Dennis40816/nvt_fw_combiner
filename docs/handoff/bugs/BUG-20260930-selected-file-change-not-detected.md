# BUG-20260930-selected-file-change-not-detected: a selected input file that changes on disk is not noticed before Build

Status: Application merged to `1.3.0`; Presentation (R43) fixed on `feature/1.3.0/ui-r43`, merge pending.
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
Evidence: the code paths above; at that time no test covered a file changed after selection.
Owner: unassigned; `1.2.7` item R43 (decision 212).
Resolution: Application checks Build inputs. Presentation shows the toast and unselects the named files.

## 2026-11-29 Application part

Decisions 203 and 311 govern the Build-start check.
The dated notes in SPEC and ADRs 0048/0049 narrow the older no-reopen wording.
Standard Merge, AB Merge and CtrlRAM Replace check selected paths before admission.
The check reuses `FileStamp` and identity-only `ISelectedFileContentInspector`.
Changed length, hash or unstable inspection returns `input.artifact.content-snapshot-mismatch`.
Missing or unreadable files return `input.artifact.read-failed`.
Issues identify each binding in binding order. No destination is prepared.
Execution still uses immutable accepted bytes. Preview and General are unchanged.
Presentation shows "Build blocked" and "No output". It keeps the old report.
R43 still needs the toast and cleared selection.
The pull request records the test runs.

## 2026-11-29 Presentation part (R43)

A Build refused with either code unselects only the bindings the issues name, through the user's own clear path.
The shell toast names the files and asks to select them again, in English and Traditional Chinese.
Other selections, "Build blocked", "No output" and the old report stay.
A selection, IC or mode that changed after the Build started is left alone.
Only Build reads the files, so output confirmation preparation needs no change.
