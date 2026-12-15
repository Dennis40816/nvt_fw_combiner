# BUG-20261215-launcher-s7-install-failure-detail: Ordinary install failure details differ from Core

Status: open
Severity: P2
Found: 2026-12-15, Codex / GPT-6, during slice 7 adoption at `feature/1.3.0/launcher-s7-repositories@f019dbf73465480750f1ce4f4033a531532b0464`.
Where: `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.Installation.cs:96`; Core export `src/Nvt.Core/Launcher/Repository/FileSystemManagedVersionRepository.Installation.cs:24`.
Observed: If the managed-root write custody cannot be acquired (for example ordinary lock contention or access denial), NFC returns `PromotionFailed` with null `FailureDetail`; Core 0.9.13 returns the same issue with `managed-root-capture:<issue>`. This is a static comparison, not a reproduced runtime failure.
Expected: Slice 7's explicit zero-behavior/output-change contract permits adoption only without changing these result values. Neither implementation is declared defective independently of that adoption contract.
Evidence: NFC line 96 calls `Failure(ManagedVersionInstallIssue.PromotionFailed)`; Core lines 24-25 call `Failure` with `Observe("AcquireManagedRoot", acquired, $"managed-root-capture:{acquired}")`. The helper retains that detail in the public result.
Owner: unassigned, launcher adoption caller.
Resolution: Unresolved compatibility decision. Both NFC managed-repository partial files and their verifier/reader dependencies are retained unchanged, as the brief requires. No package change or product fix is authorized here.
