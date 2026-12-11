# BUG-20261211-nt51951-ab-ldc-auxiliary-authoring: AB authoring treats every optional selection as DP

Status: fixed
Severity: P1
Found: 2026-12-11, Codex primary, while publishing the second NT51951 LDC change, at feature/1.3.0/nt51951-ldc-ab-publish@11c3d34853d920a9c0e52db4a4c932315b2fda23 plus the local publication patch.
Where: src/NvtFwCombiner.Application/Authoring/AbMergeAuthoringExperience.Format.cs; AbMergeAuthoringExperience.cs; AbMergeAuthoringExperience.Readiness.cs
Observed: After the LDC publication, Normal implicitly selects LDC, Dummy rejects it, and retained no-LDC authoring loses the optional picker binding.
Expected: Infer Normal/Dummy from the declared DP address space, retain the current optional picker declaration, and compile the actual captured LDC/TP selection. Per ADR 0090 and the owner's 2026-12-11 AB publication task.
Evidence: OptionalLdcAbAuthoringAcceptsPublishedInputAsync and AbBuildAcceptsOptionalLdcAsync pass for Normal and Dummy. ReleaseExampleScreenshots.Nt51951AbMergeOffersOptionalLdc selects LDC after loading DP/TP in both themes.
Owner: Codex primary, feature/1.3.0/nt51951-ldc-ab-publish.
Resolution: Fixed in the uncommitted local patch. Frozen Bootstrap verification: 658 passed, 1 existing provenance skip; screenshot cases: 2 passed. No integration or publication claimed.
