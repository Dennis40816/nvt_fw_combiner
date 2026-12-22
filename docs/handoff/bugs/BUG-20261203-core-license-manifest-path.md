# BUG-20261203-core-license-manifest-path: Core license path is outside release manifest admission

Status: fixed
Severity: P1
Found: 2026-12-03, Codex (configured model not exposed), while preparing Core A0/A1 at feature/1.3.0/core-package@bfd6da2ccf7ceff9a2e927edd42565575056fb4e
Where: docs/contracts/release-manifest-v1.schema.json:214; scripts/package.ps1
Observed: A new licenses/Nvt.Core/LICENSE entry with role license matches no file branch in the current or v1.2.1 schema. Installed v1.2.1 updaters reject it before DTO admission.
Expected: Core adoption ships the package's license in an admitted release, per ADR 0083.
Evidence: v1.2.1:docs/contracts/release-manifest-v1.schema.json, lines 195-285, enumerates the closed path/role branches; v1.2.1 ManagedPackageVerifier.cs, lines 51-56, validates that schema first.
Owner: Claude Code (Sonnet 5.5), feature/1.3.0/core-package
Resolution: Fixed by the change that carries this update, on top of bfd6da2cc. Owner decision 2026-12-03 09:40: 1.3.0 may break in-app update from 1.2.x. The current schema admits exactly that path with role license; the packager ships the file. Installed 1.2.x still rejects it, by decision. Test evidence: tests/scripts/test_release_manifest_compatibility.py. The .NET install test and a full release package were not run by this change's author.
