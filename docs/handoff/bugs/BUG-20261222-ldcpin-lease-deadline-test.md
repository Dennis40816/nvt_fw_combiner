# BUG-20261222-ldcpin-lease-deadline-test: Windows lease deadline case fails its existing assertion

Status: open
Severity: P2
Found: 2026-12-22, primary Codex, feature/1.3.0/n109-ldc-label@cca28c054e9cda1580f010ef1840ccc62a6db56f
Where: tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemVersionManagerWriteLeaseTests.cs:351
Observed: WindowsLeaseHolderReadyAfterDeadlineFromStartedStaysTimedOut fails Assert.True during the full project run.
Expected: The existing lease-ready/deadline contract and assertion pass.
Evidence: artifacts/ldcpin-final-Infrastructure.out; full project has 1830 passes and 3 failures.
Owner: unassigned
Resolution: No change or retry; cause remains unverified and is outside LDC naming/identity scope.
