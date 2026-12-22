# BUG-20261209-synthetic-evidence-separation: Synthetic samples lack enforced naming and separation

Status: fixed
Severity: P2
Found: 2026-12-09, Codex, during syn12 inventory at feature/1.3.0/synthetic-guard@f12dae6c37c8564b5f23959e53b0b97a351f4f0a
Where: testdata/public-synthetic/dp-replace/nt51950-nt51951-dp-replace-oracle-v1.json:36
Observed: Six matrix rows have no case name, two names omit synthetic, and the file name also omits synthetic. The existing canonical validator accepts unnamed or misplaced synthetic samples and a synthetic runner reused as Golden evidence.
Expected: The owner's N-12 decision requires synthetic in the sample file or case name, excludes synthetic samples from both Golden trees, and excludes SyntheticOracle results from Golden counts and release evidence. See docs/contracts/canonical-golden-manifest-v1.md, Synthetic samples.
Evidence: syn12-red1 ran 11 tests: seven negative controls failed, three tests passed, and the new repository check errored because the guard did not yet exist. syn12-1 passes all 108 canonical-validator tests and 21 release-Golden orchestration tests, including extra passed synthetic results excluded from ledger counts.
Owner: syn12, feature/1.3.0/synthetic-guard
Resolution: Extend scripts/canonical_golden_validation.py, name all eight synthetic cases, and document the policy. No firmware values, expected hashes, Golden files or release counting implementation changed. The nvt-testdata mirror carries the same eight names at commit 57430981 on branch nfc/syn12-caseids, and the pin points there. The host reviewed the change and ran the structure verification (PASS) and the guard on that mirror (0 errors).
