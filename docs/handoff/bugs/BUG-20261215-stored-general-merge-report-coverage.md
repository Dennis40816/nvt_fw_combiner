# BUG-20261215-stored-general-merge-report-coverage: Stored report oracle omitted its full digest

Status: fixed
Severity: P2
Found: 2026-12-15, Codex reviewer (inherits parent), during Task 53c local review at feature/1.3.0/53-retire-v2@9bbf5b0162d5a715844f28d602139bb046862582 plus the uncommitted step-2 patch
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcStoredGeneralMergeDeliveryExpectations.cs, AssertReport
Observed: The first local rewrite compared report keys and selected stored fields but omitted normalizedReportSha256 without evidence of incompatible serialization. Other report content could change unnoticed.
Expected: Task 53c requires the IC result to retain the stored independent V2 expectation; existing DeliveredReportComparison owns source-pin validation and report normalization.
Evidence: Independent step2_review read the exact local diff and DeliveredReportComparison.NormalizeDeliveredReport. No production behavior was changed.
Owner: Codex primary, feature/1.3.0/53-retire-v2
Resolution: Local correction passes each actual publication to the existing normalizer and compares the complete normalized report digest. Verified by the five-method Release filter: 74 passed, 0 failed, 0 skipped on the corrected local step-2 snapshot. No stored expectation was edited.
