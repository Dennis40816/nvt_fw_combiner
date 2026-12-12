# BUG-20261211-package-empty-golden-launcher: Empty Golden markers block package admission

Status: fixed
Severity: P1
Found: 2026-12-11, Codex (model identifier unavailable), owner-supplied release preparation evidence at feature/1.3.0/package-no-empty-files@86e855e9a4611f851ade3d652769af5e3511f8b8.
Where: scripts/package.ps1, scripts/smoke-release.ps1, ManagedPackageVerifier.cs:502.
Observed: six empty Golden provenance markers enter the package, but the installed launcher requires every release-manifest file size to be positive. Removing the markers from the Golden projection also fails the current release smoke's fixed projection count.
Expected: omit empty reference payloads and reject nonpositive manifest sizes before packaging; release smoke must agree with the resulting package selection.
Evidence: out/pkg-empty-red.log reproduces 215 projected files instead of 209; out/pkg-empty-green.log passes both regressions; out/pkg-empty-pytest.log records 97 passed / 7 deselected; out/pkg-empty-smoke-compatibility.log records the incompatible smoke projection check.
Owner: integrating session, feature/1.3.0/package-no-empty-files.
Resolution: fixed on feature/1.3.0/package-no-empty-files. The six empty provenance files keep their canonical entries, counts and hashes. The release allowlist marks them with the existing private-reference storage, so the package leaves them out (167 public artifact paths, seven excluded provenance references). The canonical Golden validator accepts that storage difference only for empty provenance files. The release rehearsal now runs the distribution Launcher smoke on the same package. nvt-testdata pull request 29 carries the same allowlist. Release package and Golden policy script tests: 361 passed.
