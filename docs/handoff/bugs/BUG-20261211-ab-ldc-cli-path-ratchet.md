# BUG-20261211-ab-ldc-cli-path-ratchet: AB LDC added a second CLI path-normalization branch

Status: fixed
Severity: P2
Found: 2026-12-11, Codex primary (GPT-6), while reproducing PR 911 CI failures, at feature/1.3.0/nt51951-ab-ldc-publish-pin@24dee6655 plus the local patch.
Where: src/NvtFwCombiner.Cli/AbMergeCliCommandHandler.cs
Observed: ConceptUseDoesNotGrow(path-guard) reported 2 inline uses against baseline 1.
Expected: The new optional input must use the existing input-option dictionary and normalization loop; concept baselines cannot rise.
Evidence: ConceptOwnerRatchetTests.ConceptUseDoesNotGrow(path-guard) failed locally before the change and passed afterward. Initial and final evidence: local test-area TRX files of the reproduction and final runs; all listed methods pass.
Owner: Codex primary; integrating session owns commit and publication.
Resolution: Fixed in the uncommitted patch. The selected LDC joins the existing input loop; the separate Path.GetFullPath block and LDC exception in the unused-option guard were removed. Final scoped verification: 1500 passed, 1 existing private-provenance skip. No commit, push or GitHub write.
