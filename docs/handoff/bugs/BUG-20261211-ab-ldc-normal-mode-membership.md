# BUG-20261211-ab-ldc-normal-mode-membership: Normal AB mode became Dummy when DP was absent

Status: fixed
Severity: P1
Found: 2026-12-11, Codex primary (GPT-6), while reproducing PR 911 CI failures, at feature/1.3.0/nt51951-ab-ldc-publish-pin@24dee6655 plus the local patch.
Where: src/NvtFwCombiner.Application/Authoring/AbMergeAuthoringExperience.Format.cs
Observed: Normal requests without DP compiled the DP-free contract, and partial legacy inspection changed exact authority.
Expected: Normal and Dummy are explicit modes; only the optional LDC follows actual selection, per ADR 0090 and ExplicitDpModeEnforcesSessionMembership.
Evidence: AbMergeRuntimeAdmissionTests.ExplicitDpModeEnforcesSessionMembership; AbMergeFormatRuntimeTests.FirstConfigurationSavePreservesInputRequirementsAsync; LegacySingleSlotInspectionRetainsOriginalExactAuthorityAsync; FirmwareInspectionSlotTests.AbMergeAcceptsEveryRequiredInputOrder. Initial and final evidence: local test-area TRX files of the reproduction and final runs; all listed methods pass.
Owner: Codex primary; integrating session owns commit and publication.
Resolution: Fixed in the uncommitted patch. ResolveCapturedFormat now chooses the DP member from dpMode and auxiliary members from normalized inputs. Final scoped verification: 1500 passed, 1 existing private-provenance skip. No commit, push or GitHub write.
