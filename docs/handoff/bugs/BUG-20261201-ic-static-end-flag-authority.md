# BUG-20261201-ic-static-end-flag-authority: Static IC publication inherits forbidden legacy end-flag authority

Status: fixed
Severity: P1
Found: 2026-12-01, primary Codex (model not exposed), during nfc-dyfix at feature/1.3.0/ic-swdyn2@2227d252ad55b80663bc56734626c171e6bbfdbb
Where: IcBuiltInFirmwareSource.StaticCompilation.cs; IcPhysicalMapCompilationContext.Declarations.cs
Observed: Seven dy5-Bootstrap static-publication cases reject physical declarations. The static projection carries the canonical family's legacy compatibility end-flag resolution into an IC context that explicitly rejects that authority.
Expected: IC physical contexts carry only accepted declared end-flag facts; IcEndFlagRefusesLegacyAndOutOfRange retains that invariant. Complete static parity also requires independently matching end-flag semantics.
Evidence: StaticRoutePublishesCompleteV2Product failures in dy5-Bootstrap.txt; ValidateDeclarations rejects UsesLegacyCompatibilityRead; FirmwareNvtEndFlagMigration owns the closed family compatibility set.
Owner: IC integration / firmware owner
Resolution: Fixed in #820: static IC contexts accept the family's legacy compatibility resolution, and the static routes pass the formal route closure. This follows the temporary end-flag compatibility seam the owner decided on 2026-12-01 (ADR 0088), which replaces the Expected line above. The refusal test is now `IcEndFlagRefusesUnresolvedAndOutOfRange`. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: No local bypass. Supply or reconcile explicit IC end-flag authority before claiming availability or parity; do not convert legacy compatibility to unresolved or widen the closed compatibility set.
