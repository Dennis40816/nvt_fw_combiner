# BUG-20261204-gm22f-locked-primary-destination: Locked primary output escapes typed refusal

Status: fixing
Severity: P2
Found: 2026-12-04, Codex primary runtime, while investigating gm22b evidence at 742052913d5eb0526beac318bd1a6afe320f5f12.
Where: ProtectedCompositionDestinationProvider.Prepare and ProtectedPathGuard.ExistingFilesShareIdentity.
Observed: Standard Merge and General Merge Application Build throw IOException wrapping a sharing violation; CLI exits 70 with raw error text. Existing destination bytes and directory entries remain unchanged.
Expected: SPEC.md's accepted 2026-08-09 report-and-delivery decision requires delivery failures in typed form. Existing CompositionPreRunRefusalException carries pre-execution issues; CLI already renders it as composition failure (exit 1).
Evidence: gm22f-red3: both Application and both CLI regression cases fail their typed-shape assertions after byte-preservation and complete-directory assertions pass. Format/build pass. gm22f-red's Standard cases had invalid synthetic FWConfig and do not establish this defect.
Comparison: git show 769cb16cb521c0cbb3022757dc815e86b711c99b shows the same identity guard, destination provider and Application execution owner; relevant CLI catches are unchanged. This predates the switch line.
Owner: gm22f primary runtime; Infrastructure protected destination provider, with Application owning typed refusal and CLI owning exit presentation.
Resolution: pending scoped verification. Local patch translates primary protection-check IOException/UnauthorizedAccessException through the existing refusal factory. Firmware bytes, alias checks and atomic publication are unchanged. Late commit I/O and ArgumentException alias refusal are outside this proven correction.
