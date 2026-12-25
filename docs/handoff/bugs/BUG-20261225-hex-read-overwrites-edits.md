# BUG-20261225-hex-read-overwrites-edits: A pending Hex load discards newer edits

Status: fixing
Severity: P1
Found: 2026-12-25, Commander review, checked by Codex (GPT-6) on `feature/1.3.x/pending-read-and-exit@981f2d336e75`
Where: `RawBinaryEditorFileSession.cs:85-97`
Observed: After discard consent, the old document stays editable during the read. The load generation still matches after a byte edit, so the read replaces the buffer and clears undo.
Expected: Keep the current document, load receipt and history when the document changes during the read. See ADR 0014 and the pending-read task.
Evidence: Source inspection. On the base, `EditDuringPendingReadPreservesDocumentAndUndoHistory` should fail at `Assert.False(result.Succeeded)`. Execution is pending.
Owner: Codex, `feature/1.3.x/pending-read-and-exit`
Resolution: R1, extend-owner. The local patch checks `RawBinaryEditorSession.WorkingRevision` inside the load gate on the caller's context. A failed `RawBinaryEditorFileResult` reaches `HexEditorWorkspaceViewModel.LoadAsync` without replacing the receipt. The existing `HexEditorFileOperationFailedContextDetail` and `HexEditorRetryOpenAction` describe the incomplete operation.
Pending: The Git index was read-only. Commit and test execution remain with the caller.
Next in a reserved slot with the test area set: `dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --no-restore --filter "FullyQualifiedName~WorkbenchRawBinaryEditorLoadTests"`
