# BUG-20261222-ldcpin-lease-deadline-test: Windows lease deadline case fails its existing assertion

Status: fixed
Severity: P2
Found: 2026-12-22, primary Codex, feature/1.3.0/n109-ldc-label@cca28c054e9cda1580f010ef1840ccc62a6db56f
Where: tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemVersionManagerWriteLeaseTests.cs:351
Observed: WindowsLeaseHolderReadyAfterDeadlineFromStartedStaysTimedOut fails Assert.True during the full project run.
Expected: A ready file first observed after the readiness deadline still yields `readiness timed out after 1s`.
Evidence: artifacts/ldcpin-final-Infrastructure.out; full project has 1830 passes and 3 failures.
Cause: The child slept after writing STARTED. `LeaseHolderOutput.ReadStdoutAsync` timestamped the parent's read.
A delayed read could occur after the ready file already existed, failing the elapsed-time assertion before the
test checked deadline precedence.
Owner: Codex, `feature/1.3.x/steady-tests`.
Resolution: Local test correction on 2026-12-26. It passed five local runs and fails when readiness is checked before the deadline. Pass `WaitForReadyFileAsync` a monotonic start
two seconds in the past, an existing file and a live process with the original one-second deadline.
`WindowsSlowLeaseHolderStartWithPromptReadinessPasses` still exercises STARTED and timely readiness in a real child.
