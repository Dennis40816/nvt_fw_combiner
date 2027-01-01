# BUG-20261130-release-manifest-forward-compatibility: IC receipt member breaks installed readers

Status: fixed
Severity: P1
Found: 2026-11-30, Codex (configured model not exposed), lane nfc-manif at feature/1.3.0/manifest-compat@315a2ff4c45a14214f9acb9834a4ea4bd20a71bb
Where: scripts/package.ps1; docs/contracts/release-manifest-v1.schema.json
Observed: The packager adds embeddedIcReceiptSha256 to the closed release manifest. Installed v1.2.0/v1.2.1 schema and strict DTO reject it before complete package admission.
Expected: Commander's 2026-11-30 decision keeps the installed manifest shape and moves receipt custody to the existing provenance asset, preserving source/executable comparison and all negative checks.
Evidence: git show v1.2.0 and v1.2.1 schema/ManagedPackageVerifier sources: additionalProperties=false and UnmappedMemberHandling.Disallow, no receipt member. Both frozen schemas have raw SHA-256 0e060a1d8e5fcd29bd828b6c9561e56f2a28115e519f614f5eb18d1b15f60020.
Owner: nfc-manif, feature/1.3.0/manifest-compat
Resolution: Fixed in #758: the receipt digest is in the provenance asset (`scripts/package.ps1`) and the closed manifest rejects it (`tests/scripts/test_release_manifest_compatibility.py`). 1.2.0 and 1.2.1 still cannot update in the app for another reason, the license file path, which the CHANGELOG states. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Local patch prepared; host schema tests, analyzer/build, full legacy-verifier package check, standalone smoke and R3 release-owner review remain pending. Local tests could not start because user-level NFC_TEST_AREA_ROOT is absent.
