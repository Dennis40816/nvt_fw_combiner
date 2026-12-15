# BUG-20261215-setup-removal-admission-path: Interrupted removal rereads admission as a directory

Status: open
Severity: P2
Found: 2026-12-15, Codex/GPT-6, while inspecting launcher slice 8 at feature/1.3.0/launcher-s8-setup-recovery@797bdfb8b1538e41e6cd5ecc3135ef394e449a17; originally identified in the owner's brief.
Where: src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedSetupRecoveryExecution.cs:813; FileSystemManagedVersionRepository.cs:365.
Observed: VerifySurvivingPrefixFilesAsync passes a complete .managed-admission.v1.json path to ReadAdmissionAsync. That method appends the filename again, so a retained admission after interrupted removal fails the surviving-prefix proof.
Expected: The reader receives the version directory. The owner accepted pinned Core 0.9.13 as the reference for this recovery behavior on 2026-12-15.
Evidence: Static call/argument comparison with exported Core Recovery/Execution/FileSystemManagedSetupRecoveryExecution.Prefix.cs. No tests/builds executed, per owner instruction.
Owner: unassigned, launcher Core adoption.
Resolution: Not patched locally. Recovery execution remains unchanged because Core's execution token, evidence and request construction are internal. The owner explicitly prohibited fixing the retiring NFC copy.
