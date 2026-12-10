# BUG-20261204-gm22f-locked-primary-destination: Locked primary output escapes typed refusal

Status: fixed on `feature/1.3.0/gm22f-locked-output`; merge pending
Severity: P2
Found: 2026-12-04, Codex primary runtime, while investigating gm22b evidence at 742052913d5eb0526beac318bd1a6afe320f5f12.
Where: ProtectedCompositionDestinationProvider.Prepare and ProtectedPathGuard.ExistingFilesShareIdentity. The CLI output pre-check (CliCompositionRunSupport, MergeCliCommandHandler) reaches the same guard before Execution.
Observed: Standard Merge and General Merge Application Build throw IOException wrapping a sharing violation; CLI exits 70 with raw error text. Existing destination bytes and directory entries remain unchanged.
Expected: SPEC.md's accepted 2026-08-09 report-and-delivery decision requires delivery failures in typed form. Existing CompositionPreRunRefusalException carries pre-execution issues; CLI already renders it as composition failure (exit 1).
Evidence: gm22f-red3: both Application and both CLI regression cases fail their typed-shape assertions after byte-preservation and complete-directory assertions pass. Format/build pass. gm22f-red's Standard cases had invalid synthetic FWConfig and do not establish this defect.
Comparison: git show 769cb16cb521c0cbb3022757dc815e86b711c99b shows the same identity guard, destination provider and Application execution owner; relevant CLI catches are unchanged. This predates the switch line.
Owner: PC-NFC (Claude Opus 5.5), feature/1.3.0/gm22f-locked-output; Infrastructure protected destination provider, with Application owning typed refusal and CLI owning exit presentation.
Resolution: The destination provider translates a primary protection-check IOException or UnauthorizedAccessException through the existing refusal factory as `output.destination-refused`. The CLI output pre-check leaves an unverifiable destination to Execution, which repeats the check and returns that refusal; alias and reparse-point refusals keep exit 70. On base 5290ccce3, LockedMergeDestinationTests fail 5 of 5 without the product change, fail the 2 CLI cases with exit 70 when only the CLI change is removed, and pass 5 of 5 with the fix. Firmware bytes, alias checks and atomic publication are unchanged. Atomic-writer I/O during commit and ArgumentException alias refusal keep their earlier behavior.
