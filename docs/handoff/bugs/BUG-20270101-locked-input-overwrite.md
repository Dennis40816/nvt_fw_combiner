# BUG-20270101-locked-input-overwrite: A locked input is mistaken for an output alias

Status: fixed
Severity: P2
Found: 2027-01-01, Codex (GPT-6), checking audit item 4 at fix/1.3.x/locked-input-overwrite-message@82a3915d90ea
Where: src/NvtFwCombiner.Infrastructure/Files/ProtectedPathGuard.cs:106-145
Observed: With an existing output, a sharing violation on a different input triggered the overwrite refusal.
Expected: Customized Merge can rebuild from accepted bytes when an input is unavailable, per AcceptedSessionCompositionExecution.SelectedFiles.cs:79-89.
Evidence: ExistingFilesShareIdentity returned true for any input open failure. RebuildReplacesDistinctOutputWhileInputIsLocked holds the input through preparation and commit.
Owner: Codex, fix/1.3.x/locked-input-overwrite-message
Resolution: Reuse LocalFileIdentity.RefersToSameFile and check the output lock separately. The Infrastructure and Bootstrap tests passed on 2027-01-01.
