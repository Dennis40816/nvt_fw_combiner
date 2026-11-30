# BUG-20261130-embedded-ic-loader-version-not-admitted: Embedded source lacked loader version admission

Status: fixed
Severity: P1
Found: 2026-11-30, Codex (model not exposed), while implementing nfc-src-gate, at feature/1.3.0/ic-src@040c7fcd10d685473109092c3f4638e6979dcfb4
Where: eng/ic-tree/build_receipt.py:58 and src/NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeReceipt.cs:7 (baseline)
Observed: the build tool accepted arbitrary nonempty loader semantic versions into H3; the receipt carried no explicit version for runtime admission.
Expected: accept exactly the implemented version owned by scripts/ic_files_refs.json, and reject mismatches with both versions, per the nfc-src-gate owner brief.
Evidence: test_different_nonempty_loader_version_changes_h3_but_is_accepted_today characterized this acceptance. Static evidence only; tests were not run locally.
Owner: nfc-src-gate, feature/1.3.0/ic-src
Resolution: Fixed on the integration branch. The host build and the affected tests pass there.
