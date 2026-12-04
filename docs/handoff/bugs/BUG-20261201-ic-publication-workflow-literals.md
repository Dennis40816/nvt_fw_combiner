# BUG-20261201-ic-publication-workflow-literals: Dynamic publication duplicates Domain workflow identifiers

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.Dynamic.Publication.cs
Observed: WorkflowIdsStayDomainBacked rejects production workflow string literals.
Expected: ExperienceIds owns canonical workflow identifiers.
Evidence: dy5-Architecture.txt: WorkflowIdsStayDomainBacked. Host logs describe the original head, not this patch.
Owner: IC integration host
Resolution: Replace both literals with existing ExperienceIds members; no allowlist change. No dotnet command was executed; build, analyzer and behavioral verification remain pending.
