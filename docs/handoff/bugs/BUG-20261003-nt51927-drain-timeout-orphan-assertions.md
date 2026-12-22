# BUG-20261003-nt51927-drain-timeout-orphan-assertions: the timeout-orphan test lacks three assertions

Status: fixing (on `feature/1.3.0/drain-test-and-records`; merge pending)
Severity: P3
Found: 2026-10-03, Claude Code commander (Claude Opus 5.5), during the independent review of #538 at `3d16b8b2d`.
Where: `tests/NvtFwCombiner.Infrastructure.Tests/ExternalTools/SystemExternalProcessRunnerLifetimeTests.cs:479`,
`OrphanHoldingOutputAfterTimeoutIsBoundedAndReported`.
Observed: the test checked the timeout, cleanup result and cleanup time.
It did not check retained text, the absence of `Detached`, or the released capacity.
Expected: check all three outcomes, as the exit-orphan test does.
Evidence: the change on base `a08ba948d` writes a fixed marker before the existing parent-exit handshake
(`SystemExternalProcessRunnerLifetimeTests.cs:498`). It supplies a private capacity at line 510.
Lines 532, 533 and 534 check retained text, no `Detached` phase and zero capacity in use.
`src/NvtFwCombiner.Infrastructure/ExternalTools/SystemExternalProcessRunner.cs:92` calls `Release` before the run returns.
`SystemExternalProcessRunner.Invocation.cs:150` reports detachment if work is still pending.
Otherwise, `SystemExternalProcessRunner.Invocation.cs:187` returns capacity inline.
Owner: Codex, `feature/1.3.0/drain-test-and-records`.
Resolution: merge pending. Record the merge SHA and its CI run after the merge.
The assertions follow the existing exit-orphan test. No sleep or timing assertion was added.
No production code changed.
Related: [original drain evidence](BUG-20261002-nt51927-fw132-evidence-build-flake.md).
