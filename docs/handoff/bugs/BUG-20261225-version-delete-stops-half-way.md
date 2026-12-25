# BUG-20261225-version-delete-stops-half-way: a version delete that meets a held file can never be retried

Status: open
Severity: P2 (the version stays listed as damaged and cannot be deleted or reinstalled from the app)
Found: 2026-12-25, Claude Code PC-NFC (Claude Sonnet 5.6), while diagnosing the upgrade-lab delete flake, at
`1.3.x`@`880086640`
Where: `FileSystemManagedVersionRepository.DeleteAsync` in Core (`Nvt.Core` 0.9.17,
`Launcher/Repository/FileSystemManagedVersionRepository.Inventory.cs`), reached through the NFC repository adapter.
Observed: with one image of the version loaded by another process, delete removes part of the folder and returns
`DeleteFailed`. In the measured case one of 27 files stayed, `Nvt.Core.dll`, and the admission document was already
gone. After the file is released, a second delete returns `UnsafeTarget` and the folder stays. A reinstall of the same
version returns `IdentityConflict`.
Expected: the message of this failure, `VersionDeleteFailed` in `ShellText.resx`, asks the user to reopen Settings and
delete again. That second delete should succeed once nothing holds the files.
Evidence:

- A temporary test on Windows, not committed: `NativeLibrary.Load` of the installed `Nvt.Core.dll`, then
  `DeleteAsync`. Result: `DeleteFailed`, 1 of 27 files left, inventory row `Damaged`/`ManifestMismatch`/`Admitted`;
  after release `UnsafeTarget`; reinstall `IdentityConflict`.
- Code reading: `DeleteAsync` calls `Directory.Delete(target, recursive: true)`, and a later call requires the
  admission document to match before it deletes anything.

Not tested: a second running window of the old version, and the Settings screen. v1.2.1 uses the same path.
Workaround: close every process that uses the version, then delete its folder by hand (not tested).
Owner: unassigned; the fix belongs to Core (delete the admission document last), and Core work is paused.
Resolution: none.
