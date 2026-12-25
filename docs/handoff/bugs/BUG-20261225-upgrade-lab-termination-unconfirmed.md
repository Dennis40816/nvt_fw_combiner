# BUG-20261225-upgrade-lab-termination-unconfirmed: under load the upgrade lab can stop with TerminationUnconfirmed

Status: open
Severity: P3 (seen once, in a test under artificial load; no user report)
Found: 2026-12-25, Claude Code PC-NFC (Claude Sonnet 5.6), while measuring the image-release wait, at
`feature/1.3.x/test-file-release` over `880086640`
Where: `FileSystemManagedVersionRepositoryTests.LocalFolderUpgradeLabSurvivesRelocationAndOfflineSwitching`, the
launch that rolls back the tampered 0.10.6 version
Observed: the launcher result was `TerminationUnconfirmed` with failed version 0.10.6, so no rollback process started
and the test timed out waiting for its process marker. One run of 12 beside 8 busy CPU processes.
Expected: the test asserts `RolledBack` after the failed candidate ends.
Evidence: the failure message of that run; `lifetime=Exited`, no marker file.
Most likely cause (not proven): the candidate process needed longer than the product's cleanup observation budget to
finish its teardown. Slow teardown was measured the same day, see
[BUG-20261225-repository-real-probe-cleanup-flake](BUG-20261225-repository-real-probe-cleanup-flake.md).
Owner: unassigned
Resolution: none.
