# BUG-20261130-staged-host-environment-policy-conflict: staged host inherits the full environment

Status: open
Severity: P2
Found: 2026-11-30, Codex, during nfc-script-host protocol preparation, at `feature/1.3.0/script-host`@`fa1795729edf48b57d0326d164cd73e4b91fc4f8`
Where: `src/NvtFwCombiner.Infrastructure/ExternalTools/SystemExternalProcessRunner.cs:96`; `tests/NvtFwCombiner.Architecture.Tests/HostInfrastructureBoundaryTests.StagedExternalProcessorHost.cs:51`
Observed: `CreateProcessStartInfo` inherits the full process environment. The architecture test explicitly forbids an environment override. There is no existing staged-host environment allowlist to reuse.
Expected: ADR 0002's security controls and the user-script brief require an environment allowlist. Legacy characterization tests require inherited environment.
Evidence: code inspection; `HostLeavesLegacyEnvironmentInheritedAndPreservesManifestTimeout` and `LegacyLaunchRequestHasNoEnvironmentOverride` lock the current behavior. No test was run in this lane.
Owner: owner/host decision required; user-script lane does not change the existing policy test without that decision.
Resolution: pending. A question proposes an optional user-script-only allowlist while retaining Legacy inheritance; this does not claim approval.
