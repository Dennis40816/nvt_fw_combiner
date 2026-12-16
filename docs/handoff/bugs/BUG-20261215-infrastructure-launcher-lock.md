# BUG-20261215-infrastructure-launcher-lock: Infrastructure launcher tests retain a lifetime lock

Status: blocked, cause unclassified
Severity: P2 verification blocker
Found: 2026-12-15, Task 53c full Release Infrastructure test attempt
Where: AnonymousPipeManagedLauncherProcessTests.InvalidPeLauncherIsTypedStartFailure and InvalidOuterReadyIsRejected
Related: AnonymousPipeManagedApplicationProcessTests.InvalidPeExecutableIsTypedStartFailure also retains version-manager.v1.json.application-lifetime.v1.lock in the attempt excluding launcher tests.
Observed: Workspace disposal failed because state.json.launcher-lifetime.v1.lock was still used by another process. The full attempt was interrupted after repeated launcher cleanup failures; it has no complete passing TRX.
Expected: Launcher process tests release their workspace lifetime lock before TempWorkspace.Dispose.
Evidence: $NFC_TEST_AREA_ROOT/53c/step4-infrastructure-final.log, including the existing test/source call stacks. Task 53c does not change the launcher implementation or these test bodies. This alone does not establish that the failure is pre-existing or caused by sandboxing.
Owner: Integrator, launcher/environment investigation outside Task 53c firmware retirement.
Resolution: A single-test sandbox-external reproduction request was rejected by automatic approval with "approval request failed". No launcher product fix or test weakening is authorized by this retirement task. Rerun this gate in the integrator's permitted environment and classify the cause before integration.
