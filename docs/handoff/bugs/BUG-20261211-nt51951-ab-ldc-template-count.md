# BUG-20261211-nt51951-ab-ldc-template-count: AB LDC 2IC runtime plan is checked against the 1IC template incorrectly

Status: fixed
Severity: P1
Found: 2026-12-11, Codex primary, while publishing the second NT51951 LDC change, at feature/1.3.0/nt51951-ldc-ab-publish@11c3d34853d920a9c0e52db4a4c932315b2fda23 plus the local publication patch.
Where: src/NvtFwCombiner.Profiles/IcFiles/IcPublishedPlanBinding.SourceEnvelope.cs
Observed: Publishing the existing AB LDC selection rejects a valid 2IC pair with Dynamic.CanonicalPlanBinding. The declared 1IC template is reconstructed only for Standard Merge.
Expected: Use the existing map-bound template admission for both Standard and AB, then compile the observed TP count through the same profile. Per ADR 0090 and the owner's 2026-12-11 AB publication task.
Evidence: SyntheticLdcAbPastesOnlyTheMapWindows covers counts 1 and 2, with and without DP; all four pass.
Owner: Codex primary, feature/1.3.0/nt51951-ldc-ab-publish.
Resolution: Fixed in the uncommitted local patch. Frozen Bootstrap verification: 658 passed, 1 existing provenance skip; screenshot cases: 2 passed. No integration or publication claimed.
