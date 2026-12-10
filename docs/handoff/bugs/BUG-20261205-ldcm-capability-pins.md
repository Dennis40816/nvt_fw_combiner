# BUG-20261205-ldcm-capability-pins: Integrated LDC source fails formal capability admission

Status: resolved locally by ldcm3; host integration pending
Severity: P1
Found: 2026-12-05, Codex primary runtime, while validating feature/1.3.0/ic-ldcm at bb6b176029bd297a0565a5fc77eb09456270b6c6 with the host-prepared b9d1d3abd/c7203d59a merge applied
Where: BuiltInFirmwareComparisonTestSupport.CreateHostAsync; GoldenHostUsesEmbeddedIcAdmission
Observed: The solution builds, but formal capability admission rejects the integrated source. GoldenRegression has 4 passes and 11 failures. The affected Bootstrap filter has 151 passes and 58 failures, including ten retained assertions for the superseded LDC window rule.
Expected: The actual candidate must satisfy reviewed capability pins before public-host or Golden execution; mismatched pins must remain refused.
Owner: host / capability-policy owner
Resolution: Open. No pin, expected byte, fixture, profile value, or admission guard was changed. The brief explicitly requires stopping a mismatched-pin item and reporting both values.

Evidence:

- `ldcm-1`: restore, format and build exit 0; Architecture 667/667, affected Domain 224/224, affected Application 74/74, ProfileContract 1448/1448. GoldenRegression exit 1, 4 passed / 11 failed. This is not a full-suite pass.
- `ldcm-2`: Bootstrap exit 1, 151 passed / 58 failed. Of these, ten failures exercise the replaced Standard LDC window rule; the other 48 stop at catalog admission, host initialization, or capability-identity assertions. Their full names and error bodies remain in the stage log. No baseline execution was performed, so these 48 are not labelled pre-existing.
- Static Standard route `route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k`:
  - Policy: `ae889c9d8501c8dd8cf356e8061c0b15f4c12aaa276a10c407acbe6c5f46b2b6`.
  - Current: `41efb0d731d524517074bcd5b25e839d55d77baf87110cd628d6c1b38c21b4c2`.
- Dynamic route `route-7-nt51926-13-general-merge-14-not-applicable-7-generic`:
  - Policy: `5c0b24c07c96a3eb46ca7d8e20a88bf615ceac5da965064dca417b31920ce547`.
  - Current: `502b9ed1295ef8f0713c3a4c78b11e3c34bd97ff5aba00c2e7af150b865acec1`.
- `ldcm-3`: build and Architecture pass; 29 Bootstrap cases pass, including 17 published Standard selections with equal complete executable fingerprints, neutral plans, and synthetic transport outputs against the unchanged V2 source. The 113-selection whole-route comparison also passes. This does not bypass or satisfy capability admission, external processing, or Golden execution.
- Logs: `<test-area>/ic-ldcm/ldcm-1-GoldenRegression.txt`, `ldcm-2-Bootstrap.txt`, `ldcm-3-Bootstrap.txt`; exact commands are retained in `ldcm-commands.txt` in the same evidence directory.

Next: The host must decide the reviewed integration/pin update, resolve retained-test disposition separately, and rerun actual candidate Golden and public-host output checks. No temporary pins are permitted in this lane.


## ldcm2 investigation, 2026-12-05

At `23a425c7cd7c85f56180ae4c57db7204bf3381bd`, the production publication owners generate 94 rows and all 94 differ from the formal policy. `ic_files.ic_unit_sha256` recomputation from the lock at the formal-pin commit `0dfe5f03b` and HEAD shows all nine IC document closures changed through the shared Standard rule. The complete tree changes from `cd080d2dede53779a48419db74ad266bccf597cbb30f800897f7a5a53a87f14e` to `3f8fcd38d55db9117ac176214649cd45a26db7296d6b42596ad1257e839fb144`; CtrlRAM publication additionally binds that tree. Updating only NT51951 pins cannot admit the catalog. No production pin or Golden file was changed.

The original 58 Bootstrap failures classify as 33 publication identity failures, two admission failures, ten superseded-window assertions, and 13 compatibility rows stopped by an inconsistent V2 test baseline. GoldenRegression's 11 failures classify as ten unavailable publications and one failed admission assertion. These are first observed failure sites, not evidence that downstream execution is correct.

`ldcm2-2`: format/build and Architecture/Domain/Application/ProfileContract/Bootstrap pass (667/224/74/1448/2); GoldenRegression is 4 passed, 11 failed. `ldcm2-3`: format/build/Architecture pass (667); Bootstrap is 153 passed, 59 failed, including one newly selected snapshot test blocked by the same publication pin. The compatibility baseline correction is recorded separately. Full row classifications and all 94 old/current identity pairs are in the ldcm2 evidence files under the worktree's test-area output directory. No formal pins have been applied. Owner disposition of the brief's fingerprint-scope restriction remains required.

## ldcm3 resolution, 2026-12-05

The host authorized all 94 formal publication pins because the shared Standard rule participates in every IC unit closure and CtrlRAM binds the complete tree. All 94 were remeasured through the current production publication owners and agree with the applied values. The three JSON files change only capability identity fields: policy 376, recipes 94, canonical manifest 94 plus nine alias source fingerprints. Complete structural comparison finds zero other value, key, list-length or ordering changes. The policy SHA-256 is `67affec30e451665b4bf081894af8e54aaa007027f32a9ca2b2ee6801baaaf0e`; its runtime, release-script and test consumers agree.

`ldcm3-3`: format/build/Architecture pass (667); affected Bootstrap is 381 passed and exactly ten retained superseded-window failures; GoldenRegression is 15/15 and policy Infrastructure is 23/23. The eleventh retained legacy row passes. Golden expectations and admission guards remain unchanged. The temporary private testdata copy differs only in its canonical manifest. Earlier unresolved-scope statements above describe their original runs and are superseded by this host-authorized local resolution. No commit, integration or publication occurred. See `report-ldcm3.md` for remaining release-policy test restrictions.
