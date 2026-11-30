# BUG-20261130-nfc-swtl-embedded-ic-trace-switch: Startup trace rejects EmbeddedIc admission

Status: open
Severity: P2
Found: 2026-11-30, Codex (configured model not exposed), during tools/admission preparation at feature/1.3.0/ic-swtl@0d2e2f8cc576b711f089e82b93a35af16513f754 plus local patch
Where: src/NvtFwCombiner.Presentation.Avalonia/StartupTraceSession.cs:95
Observed: MarkProfileAdmission handles only Prebuilt and Json; its default arm throws for the new EmbeddedIc value. The incomplete enum switch also needs host analyzer verification for IDE0072.
Expected: The actual embedded IC admission remains a distinct source under ADR 0088 and the owner-approved tools/admission task; its trace observation must not throw or impersonate an old source.
Evidence: Read the switch at lines 95-100 and the new Application Diagnostics/BuiltInProfileAdmission.cs enum/token. Production factory still selects V2, so this is a latent IC-switch blocker, not an observed production crash. No dotnet build or test was executed.
Owner: host, Presentation integration surface
Resolution: Pending host change and trace test for EmbeddedIc. The lane was explicitly forbidden to modify Presentation; no workaround or analyzer suppression was added.
