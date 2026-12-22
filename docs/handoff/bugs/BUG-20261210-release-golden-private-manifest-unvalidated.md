# BUG-20261210-release-golden-private-manifest-unvalidated: Release Golden plan validates only the in-repo manifest, private cases can raise KeyError

Status: open
Severity: P3
Found: 2026-12-10, Claude Sonnet 5.5 (PC-NFC), while fixing an independent review of review of #853, at feature/1.3.0/review-1210-fixes@db1a4792e
Where: `scripts/verify.py:4908` (validation) against `:4915` and `:4921-4926` (plan reads)
Observed: `validate_canonical_golden` checks only the in-repo canonical manifest, while `release_golden_plan` also reads manifests from the `NFC_TESTDATA_ROOT` mirror. A private case without `testDisposition` raises an uncaught `KeyError`. The run fails closed and writes no ledger.
Expected: Every manifest the plan reads is validated first, and a malformed case gives a clear error.
Evidence: Code reading; independent review of #853, relayed by the coordinator.
Owner: PC-NFC, feature/1.3.0/review-1210-fixes
Resolution: Not fixed in this branch. Validate the mirror manifests the plan reads, or report a missing field as a plan error.
