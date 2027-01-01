# BUG-20261201-ic-legacy-end-flag: IC rejects the existing V2 compatibility resolution

Status: fixed
Severity: P1
Found: 2026-12-01, primary Codex runtime, while implementing the owner-approved IC end-flag seam at feature/1.3.0/ic-end-flag@7c30b0fcddac91f6c8c11f28900fa0ef5d26fcc3.
Where: `IcPhysicalMapCompilationContext.Declarations.cs` and `IcContractProjector.Dynamic.cs`.
Observed: Both IC gates reject successful legacy end-flag resolutions already authorized by the V2 family owner.
Expected: Per the owner decision of 2026-12-01, preserve that exact family-ID-only inventory temporarily; refuse unresolved declarations.
Evidence: Source inspection; the context rejects `UsesLegacyCompatibilityRead` and the dynamic projector repeats that rejection. Runtime reproduction was not executed because this lane forbids dotnet.
Owner: IC end-flag lane, `feature/1.3.0/ic-end-flag`.
Resolution: Fixed in #820: the IC context refuses only unresolved or out-of-range end flags; regression `IcLegacyEndFlagSeamRetainsTheV2Resolution`. Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Local patch removes both redundant rejections, rejects explicitly unresolved resolutions, and adds positive and negative tests. Host compilation, tests and review remain pending; no verified-fix claim.

## Admission

- Scope: project-specific firmware compatibility projection, R2 contract seam. Base is the SHA above; production Merge and Replace stay on V2.
- Semantic owner: `FirmwareFamilyResolutionDefinition.ResolveNvtEndFlag` produces `FirmwareNvtEndFlagResolution`; `FirmwareNvtEndFlagMigration` owns the sole inventory. Disposition: `reuse`.
- Callers: `ResolvedFirmwareImageMap` resolves through that owner; IC static and dynamic projectors transfer its result to the physical context; bank composition retains the layout result. Disposition: `extend-owner` for the two IC guards.
- Search: `rg -n 'UsesLegacyCompatibilityRead|ResolveNvtEndFlag|NvtEndFlagResolution' src/NvtFwCombiner.Domain src/NvtFwCombiner.Profiles/IcFiles src/NvtFwCombiner.Infrastructure/Composition`. No adapter permission list or new semantic type is needed; `reject-duplicate` for a second family decision.
- Existing typed failure: projector `Capture<T>` maps invalid declarations to `IcFileErrorCode.InvalidCompilation`; no fallback or unresolved compatibility substitute.
- Writer/surfaces: primary runtime only; two production guard lines, existing refusal regression, a new test partial, ADR 0088 and the requested report/this evidence record.
- No byte, range, order, integrity, support, profile, expected-output or execution-model changes. No new runtime registration.
- Narrow gates: `IcRuntimeReferenceContextTests`, `FirmwareNvtEndFlagTests`, `NvtEndFlagDeclarationTests`, `IcStaticRoutePublicationTests`, `IcRuleRouteComparisonTests` and IC runtime/publication tests. Existing comparisons cover full plans, ranges, metadata, diagnostics and the end-flag result.
- Final host gates: analyzer build, scoped tests, independent host contract review and integration verification. Required release Golden execution remains separate. No red/green or byte-parity execution is claimed.
- Retirement owner: ADR 0088, IC runtime switch followed immediately by cleanup; the exact-inventory test must be removed with the seam, not updated to admit growth.

## Exact affected route set

Read-only census joins all 94 deduplicated `profiles/ic-files/catalog/routes-*.yaml` RouteIds to their declared profile IDs/versions, then their existing V2 `mapBinding.familyId`, using the current migration inventory. Every NVT locator in those inventory families still uses a non-exact search range; some maps have no NVT locator, which the same V2 owner also admits. No inference from the route name or Golden bytes supplies authority.

54 routes: 8 Standard Merge (7 static plus NT51928 dynamic), 42 CtrlRAM Replace (36 ordinary plus 6 Perfect AB bank), 3 Perfect AB Merge, 1 General Replace. The earlier report's 37 of 53 reference routes are the 36 ordinary CtrlRAM plus General Replace. Its potential list omitted dynamic NT51928 Standard.

This is a gate-impact inventory, not a passing publication, composition, metadata or execution census. Other missing declarations/authority and unknown-integrity refusals remain blocking.

```text
route-7-nt51917-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k
route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash
route-7-nt51917-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k
route-7-nt51917-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash
route-7-nt51917-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k
route-7-nt51917-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash
route-7-nt51917-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k
route-7-nt51919-14-standard-merge-13-selector-free-27-nt51919-standard-merge-256k
route-7-nt51919-15-ctrlram-replace-4-1-ic-21-nt51919-ab-merge-512k
route-7-nt51919-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash
route-7-nt51919-15-ctrlram-replace-6-2-8-ic-21-nt51919-ab-merge-512k
route-7-nt51919-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash
route-7-nt51919-8-ab-merge-13-selector-free-21-nt51919-ab-merge-512k
route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k
route-7-nt51923-15-ctrlram-replace-4-1-ic-39-nt51923-ctrlram-fw141-single-full-flash
route-7-nt51923-15-ctrlram-replace-4-1-ic-41-nt51923-ctrlram-fw141-single-tp-work-240k
route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-41-nt51923-ctrlram-fw141-cascade3-full-flash
route-7-nt51923-15-ctrlram-replace-9-2-plus-ic-43-nt51923-ctrlram-fw141-cascade3-tp-work-240k
route-7-nt51926-14-standard-merge-13-selector-free-27-nt51926-standard-merge-256k
route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw141-tp-work-240k
route-7-nt51926-15-ctrlram-replace-4-1-ic-34-nt51926-ctrlram-fw200-tp-work-240k
route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw141-full-flash-256k
route-7-nt51926-15-ctrlram-replace-4-1-ic-37-nt51926-ctrlram-fw200-full-flash-256k
route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw141-tp-work-240k
route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-34-nt51926-ctrlram-fw200-tp-work-240k
route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw141-full-flash-256k
route-7-nt51926-15-ctrlram-replace-9-2-plus-ic-37-nt51926-ctrlram-fw200-full-flash-256k
route-7-nt51926-15-general-replace-4-1-ic-39-nt51926-general-replace-full-flash-256k
route-7-nt51927-14-standard-merge-13-selector-free-27-nt51927-standard-merge-256k
route-7-nt51927-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash
route-7-nt51927-15-ctrlram-replace-4-1-ic-41-nt51927-ctrlram-fw141-single-tp-work-212k
route-7-nt51927-15-ctrlram-replace-4-2-ic-40-nt51927-ctrlram-fw132-twochip-full-flash
route-7-nt51927-15-ctrlram-replace-4-2-ic-42-nt51927-ctrlram-fw132-twochip-tp-work-212k
route-7-nt51927-15-ctrlram-replace-4-3-ic-42-nt51927-ctrlram-fw140-threechip-full-flash
route-7-nt51927-15-ctrlram-replace-4-3-ic-44-nt51927-ctrlram-fw140-threechip-tp-work-212k
route-7-nt51928-14-standard-merge-13-selector-free-31-nt51928-dual-capacity-256k-512k
route-7-nt51928-15-ctrlram-replace-4-1-ic-39-nt51928-ctrlram-fw141-single-full-flash
route-7-nt51928-15-ctrlram-replace-4-1-ic-41-nt51928-ctrlram-fw141-single-tp-work-212k
route-7-nt51928-15-ctrlram-replace-4-2-ic-40-nt51928-ctrlram-fw132-twochip-full-flash
route-7-nt51928-15-ctrlram-replace-4-2-ic-42-nt51928-ctrlram-fw132-twochip-tp-work-212k
route-7-nt51928-15-ctrlram-replace-4-3-ic-42-nt51928-ctrlram-fw140-threechip-full-flash
route-7-nt51928-15-ctrlram-replace-4-3-ic-44-nt51928-ctrlram-fw140-threechip-tp-work-212k
route-7-nt51929-14-standard-merge-13-selector-free-27-nt51929-standard-merge-256k
route-7-nt51929-15-ctrlram-replace-4-1-ic-21-nt51929-ab-merge-512k
route-7-nt51929-15-ctrlram-replace-4-1-ic-39-nt51929-ctrlram-fw200-single-full-flash
route-7-nt51929-15-ctrlram-replace-6-2-8-ic-21-nt51929-ab-merge-512k
route-7-nt51929-15-ctrlram-replace-6-2-8-ic-39-nt51929-ctrlram-fw1x-cascade-full-flash
route-7-nt51929-8-ab-merge-13-selector-free-21-nt51929-ab-merge-512k
route-7-nt51932-14-standard-merge-13-selector-free-27-nt51932-standard-merge-256k
route-7-nt51932-15-ctrlram-replace-4-1-ic-21-nt51932-ab-merge-512k
route-7-nt51932-15-ctrlram-replace-4-1-ic-38-nt51932-ctrlram-fw1x-single-full-flash
route-7-nt51932-15-ctrlram-replace-6-2-8-ic-21-nt51932-ab-merge-512k
route-7-nt51932-15-ctrlram-replace-6-2-8-ic-40-nt51932-ctrlram-fw200-cascade-full-flash
route-7-nt51932-8-ab-merge-13-selector-free-21-nt51932-ab-merge-512k
```
