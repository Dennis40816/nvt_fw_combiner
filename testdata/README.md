# Test Data Policy

This repository normally excludes real firmware and expected output BIN files.

The `testdata/golden/` tree is a narrow exception for owner-approved regression fixtures. Every tracked BIN in that tree must be listed by a manifest with source provenance, file size, and SHA-256 so CI can detect drift.

`testdata/golden/ctrlram-replace/` contains manifest-pinned, owner-approved
CtrlRAM Replace evidence. Dated committed intakes include their approved payloads
and expected outputs; remaining parity and review work is repository-owned.

Public synthetic fixtures may still be used for behavior tests that do not need firmware parity evidence.

## Synthetic samples

- Every synthetic sample must contain `synthetic` (case-insensitive) in its file
  name or case name. A directory name alone is insufficient; a multi-case file
  without `synthetic` in its file name must name every case accordingly.
- Synthetic samples stay outside `testdata/golden/**` and the configured external
  test-data mirror's `golden/**`. Canonical `routeEvidence` may record a
  `synthetic-oracle` classification and reference a sample or named test elsewhere;
  this metadata is not a Golden case or payload.
- `SyntheticOracle` results never contribute to Golden counts, Golden ledgers,
  or release Golden evidence. Golden case runners cannot reuse a synthetic oracle
  runner. The canonical Golden validator enforces sample naming, placement and
  this evidence boundary for the repository copy and `NFC_TESTDATA_ROOT` mirror.
- A pull request adding synthetic samples must list every sample location in its
  body, including named generated test cases. This is a review process requirement.
