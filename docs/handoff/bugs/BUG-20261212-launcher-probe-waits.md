# BUG-20261212-launcher-probe-waits: Launcher process tests assume short wall-clock waits

Status: open (completion cancellation recurred)
Severity: P2
Found: 2026-12-12, Codex (GPT-6) during the baseline on feature/1.3.0/05b-launcher-supervision-guard@326fb97ff854c93e3ffe01203dad95b0dffbceb2
Where: AnonymousPipeManagedLauncherProcessTests and AnonymousPipeManagedApplicationProcessTests
Observed: Nested READY writer contention expected a sub-second return despite lifetime cancellation. The LKG and live-launch probes timed out. Two cancellation probes observed unconfirmed termination.
Expected: Wait for explicit cancellation under contention, allow healthy probe startup and verify termination of the running probe.
Evidence: Infrastructure VersionManagement baseline had five failures in 679 cases.
Owner: Codex, feature/1.3.0/05b-launcher-supervision-guard
Resolution: Cancel pending waits explicitly, observe the probe marker before testing cancellation, and use the shared startup guard for healthy launches. All 679 cases passed locally with the termination assertions intact.

05c recurrence on the local patch over `ba5036a9` (2026-12-12, Codex GPT-6):
`NvtFwCombiner.Infrastructure.Tests.VersionManagement.AnonymousPipeManagedApplicationProcessTests.BootstrapCompletionCancellationTerminatesAdmittedProcess`
returned `TerminationUnconfirmed` instead of `Unavailable` at line 882.
The probe uses the outer handoff's cleanup observation without running
Bootstrap writer acquisition. It passed in isolation and in the serial
VersionManagement run (679/679). The cause remains unconfirmed.

## 2026-12-26: Bootstrap cancellation probes

Cause: `StartSilentProbe` used the three-second `tree-grandchild` timer. The child could exit after publishing
its PID but before the parent requested cancellation. The manual cleanup clock does not control that timer.

Correction: `BootstrapAdmissionCancellationTerminatesStartedProcess`,
`BootstrapAdmissionPreCancellationStillTerminatesStartedProcess` and
`BootstrapCompletionCancellationTerminatesAdmittedProcess` now hold the redirected stdin writer through the
PID assertion. The dedicated `silent-probe` publishes its PID and waits for input or EOF. Both timed grandchild
modes keep their original lifetimes. The admission, completion and exit assertions are unchanged.
The corrected tests passed locally on 2026-12-26. Removing the competing exit does not establish the cause of `TerminationUnconfirmed`.
