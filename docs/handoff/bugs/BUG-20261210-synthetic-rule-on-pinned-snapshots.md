# BUG-20261210-synthetic-rule-on-pinned-snapshots: Synthetic sample rule rejects pinned parity snapshots

Status: fixed
Severity: P1
Found: 2026-12-10, Claude Code (Opus 5.5), while fixing CI run 48359992531, at feature/1.3.0/synthetic-guard@2d0ae2c010c96fad481aefbc7b2ba001f756e925
Where: scripts/canonical_golden_validation.py:1354 and scripts/v0916_parity_certification.py:1790
Observed: validate_canonical_golden always ran validate_synthetic_evidence_separation. Parity certification calls it on a snapshot of the pinned commit 1d1d1cfca, which predates the naming rule. The snapshot failed with PARITY_AUTHORITY_MISMATCH: its oracle AbMergeGoldenRegressionTests.PublicHost.cs and the eight unnamed DP replace oracle cases lack a synthetic name. With NFC_TESTDATA_ROOT set, the snapshot check also walked the current mirror instead of the snapshot.
Expected: The synthetic rule checks the repository copy and the NFC_TESTDATA_ROOT mirror only. A pinned Git snapshot keeps the rules of its own commit, per docs/contracts/canonical-golden-manifest-v1.md, Synthetic samples.
Evidence: python -m pytest tests/scripts/test_v0916_parity_contracts.py at 2d0ae2c01: 5 failed, 43 passed. One of the five expected PARITY_FIXTURE_MISSING and got PARITY_AUTHORITY_MISMATCH.
Owner: Claude Code, feature/1.3.0/synthetic-guard
Resolution: Fixed in 8de0127d646609f205ce185e22349342e7a7108c. validate_canonical_golden takes pinned_snapshot, and the parity materializer passes pinned_snapshot=True. test_v0916_parity_contracts.py, test_v0916_parity_pipeline.py and test_verify_orchestration.py: 329 passed.
