# BUG-20261211-package-empty-golden-launcher: Empty Golden markers block package admission

Status: fixing
Severity: P1
Found: 2026-12-11, Codex (model identifier unavailable), owner-supplied release preparation evidence at feature/1.3.0/package-no-empty-files@86e855e9a4611f851ade3d652769af5e3511f8b8.
Where: scripts/package.ps1, scripts/smoke-release.ps1, ManagedPackageVerifier.cs:502.
Observed: six empty Golden provenance markers enter the package, but the installed launcher requires every release-manifest file size to be positive. Removing the markers from the Golden projection also fails the current release smoke's fixed projection count.
Expected: omit empty reference payloads and reject nonpositive manifest sizes before packaging; release smoke must agree with the resulting package selection.
Evidence: out/pkg-empty-red.log reproduces 215 projected files instead of 209; out/pkg-empty-green.log passes both regressions; out/pkg-empty-pytest.log records 97 passed / 7 deselected; out/pkg-empty-smoke-compatibility.log records the incompatible smoke projection check.
Owner: integrating session, feature/1.3.0/package-no-empty-files.
Resolution: uncommitted package fix prepared; smoke policy scope awaits the owner's response. No package build, independent integration review, or publication claimed.
