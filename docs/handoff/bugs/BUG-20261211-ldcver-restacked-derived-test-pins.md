# BUG-20261211-ldcver-restacked-derived-test-pins: LDC source additions leave resource-count and compilation-receipt test pins stale

Status: fixed
Severity: P3
Found: 2026-12-11, Codex primary, during local ldcver4 stack verification at feature/1.3.0/nt51951-ldc-version-stack@e49ba88ccbba564c71e54e8a906d619ce41343f1.
Where: StandardMergeWorkbenchGoldenTests.cs; BuiltInIcTreeSourceTests.cs; IcFileTreeLoaderTests.cs; test_ic_build_receipt.py; test_ic_files_fmt.py.
Observed: The real NT51929 workbench output matches the unchanged Golden bytes, but the embedded-tree/receipt compilation fingerprint differs from PR 911's pin. The added ldc-version.yaml also increases the resource, read, typed-source and lock-entry counts by one, failing five count assertions.
Expected: Derived source identities and counts match the actual source tree, while independently approved firmware bytes, hashes, sizes and output names remain unchanged.
Evidence: Initial `v4-golden-initial`, `v4-infrastructure`, `v4-profilecontract`, `v4-python-1` and `v4-python-2-safe` results; complete fingerprint captured in `v4-golden-trace-fixed`. Local changes update only the compilation pin, its explanatory comment and the five derived count literals.
Owner: LDC version integrating session.
Resolution: Corrected locally, uncommitted. Final verification and exact test results are recorded in the owner-requested ldcver4 report; no production behavior or Golden output expectation was changed.
