# BUG-20261215-setup-post-promotion-exception: Nonfatal post-promotion failure escapes the install experience

Status: open
Severity: P2
Found: 2026-12-15, Codex/GPT-6, while inspecting launcher slice 8 at feature/1.3.0/launcher-s8-setup-recovery@797bdfb8b1538e41e6cd5ecc3135ef394e449a17; originally identified in the owner's brief.
Where: src/NvtFwCombiner.VersionManagement.Application/VersionManagement/ManagedInstallationSetup.cs:138 and :536.
Observed: InstallAndLaunchCoreAsync retains a promoted installation, but only catches caller cancellation. A nonfatal state-read/finalization failure can escape instead of returning RecoveryRequired; sequential resource cleanup can also skip later custody when disposal throws.
Expected: The owner accepted Core's post-promotion convergence on 2026-12-15. Core FirstInstallationAttempt.RunAsync catches nonfatal post-promotion failures and returns the existing RecoveryRequired outcome, and its cleanup continues releasing remaining resources.
Evidence: Static source comparison with exported Core Setup/FirstInstallationAttempt.cs:32 and :104. Existing screen text is in DistributionLauncher/LauncherWindow.axaml.cs:308. No tests/builds executed, per owner instruction.
Owner: unassigned, launcher Core adoption.
Scope: Existing behavior, not caused by launcher slice 8. The Application layer is unchanged by the slice, and the `finally` block still releases the promoted installation. Core already handles IO and unauthorized-access failures after promotion, so normal use rarely reaches the escape.
Resolution: Not patched locally. ManagedInstallationSetup is retained because translating the existing NFC writer port cannot create Core's internal IVersionManagerWriteLeaseCustody. The owner prohibited workarounds for internal Core APIs.
