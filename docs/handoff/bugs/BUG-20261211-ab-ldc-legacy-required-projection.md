# BUG-20261211-ab-ldc-legacy-required-projection: Legacy Normal AB DP was rendered optional

Status: fixed
Severity: P1
Found: 2026-12-11, Codex primary (GPT-6), while reproducing PR 911 CI failures, at feature/1.3.0/nt51951-ab-ldc-publish-pin@24dee6655 plus the local patch.
Where: src/NvtFwCombiner.Application/Authoring/AbMergeAuthoringExperience.cs
Observed: The new contract-driven card projection exposed the legacy optional DP selection-group definition as an optional Normal DP card on NT51919/NT51929/NT51932.
Expected: Every input in the legacy mode-selected exact authoring contract is required. Dummy already removes DP. ADR 0090 leaves existing selections unchanged.
Evidence: LdcSlotCardTests.PublishedMergeOptionalInputsAreLdcAndTheSeparateDummyDisplay reproduced NT51919 | ab-merge | dp-ab-input. Initial and final evidence: local test-area TRX files of the reproduction and final runs; all listed methods pass.
Owner: Codex primary; integrating session owns commit and publication.
Resolution: Fixed in the uncommitted patch. The existing Application authoring projection now marks its legacy exact members required; no Presentation classifier was added. Final scoped verification: 1500 passed, 1 existing private-provenance skip. No commit, push or GitHub write.
