# BUG-20261210-ic-build-receipt-file-count-pin: IC build receipt test still expects 83 IC files

Status: fixed
Severity: P2
Found: 2026-12-10, Claude Code (Claude Opus 5.5), while running `python -m pytest tests/scripts` after merging `1.3.0` into `feature/1.3.0/inx-footer-exec`, at `feature/1.3.0/inx-footer-exec@df84ee7ca258abf0d88c79cd66c06313b7c62ec6`
Where: `tests/scripts/test_ic_build_receipt.py:52`
Observed: `test_lf_and_crlf_have_identical_receipts` fails. The receipt lists 84 IC files, and the test expects 83.
Expected: the pinned file count equals the IC tree that the receipt covers, per `eng/ic-tree/build_receipt.py` and this test.
Evidence: `git ls-tree -r --name-only <rev> -- profiles/ic-files | wc -l` gives 83 at the merge base `462211c5e` and at trunk `db1a4792e`, and 84 at `4db4ddafb` and at the merge head. Commit `69228cb57` ("declare the INX appended footer for Standard Merge") added `profiles/ic-files/catalog/vendor-options.yaml` and left the count at 83. The defect exists on the INX branch before the merge.
Owner: unassigned
Resolution: Fixed in `40d0c29beacfe8467fc899e06460ee053bb8a022`. The exact receipt count is 84, matching all files under profiles/ic-files including catalog/vendor-options.yaml. The LF/CRLF receipt-equality assertions are unchanged. Final-head gate results are reported in report-inxfix.md.
