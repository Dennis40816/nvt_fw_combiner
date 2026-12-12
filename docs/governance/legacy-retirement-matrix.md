# Legacy Retirement Matrix

## Purpose

A legacy type is removable only when every current production consumer has one
reviewed V2 replacement and direct regression evidence. A legacy-looking name
is not itself a removal criterion. This matrix is updated in the milestone
that changes a consumer or retires an item.

## Required evidence

Each row marked `retire` must link or name:

1. the exact V2 runtime path that replaces every production consumer;
2. direct contract/application/UI tests for that path;
3. golden or owner evidence when byte behavior, a processor, range, or
   firmware metadata is involved; and
4. the commit and milestone that delete the legacy item.

## Active matrix

| Legacy item | Current consumer | Replacement requirement | Earliest retirement | Status |
| --- | --- | --- | --- | --- |
| `BuiltInStandardMergeProfiles` | None. Standard Merge runtime, CLI/UI projections, direct V2 plan contracts, and golden execution all use V2 registrations | Direct V2 plan contracts for every declared shape; owner golden bytes where supplied; workbench golden regression for all tracked production cases | `v0.9.5` | retired in `2d1ded53` (`refactor(standard-merge): retire legacy C# profiles`); unobserved NT51950/951 capacities remain release-evidence gaps, not runtime gates |
| `BuiltInReplaceProfiles.DpPerspective` and companion `DpPerspectiveCatalog` | None. NT51950/NT51951 DP Replace runtime, Standard Merge policy projection, CLI/UI display, coverage, and golden execution read the trusted V2 registrations, resolved maps, and compiled plans | Direct V2 plan contracts across all declared capacities; static deterministic output hashes; archived owner-approved legacy comparison; owner self-replacement controls | `v0.9.5` | profile definitions retired in `7578de69`; the duplicate C# family-fact catalog retired in `5da4134c`. Neither phase changes candidate policy, firmware facts, Legacy Combiner, or other Replace workflows |
| Synthetic `BuiltInReplaceProfiles` production catalog and generic Replace CLI adapter | None. DP routes through trusted V2 registrations; CtrlRAM and General Replace route through the shared Workbench planners. Equivalent synthetic definitions remain test-only compiler/application fixtures | Direct real-route CLI tests for DP, CtrlRAM, and General Replace; architecture exclusion guard; no firmware/profile/processor fact change | `v0.9.8` | retired; production no longer exposes `NT-SYNTHETIC`, fixed-profile range options, or a second profile compile/binding/IC-number route |
| `WorkbenchRawBinaryEditorContracts` mirror DTOs and projection conversions | None. The Bootstrap host session returns the Application-owned raw editor contracts directly while retaining file load and atomic Save As authority | Application editor tests, UI smoke, architecture exclusion of Presentation file I/O and firmware catalogs | `v0.9.8` | retired; no Hex Editor behavior, layout, input, output, or firmware support change |
| Dynamic General Merge C# profile construction | None. Default General Merge, CLI, and UI route through the registered logical-output V2 profiles for all built-in ICs; persisted saved rules retain only a profile-id compatibility alias | Synthetic full-output legacy/V2 differential for every then-admitted IC, retained as a hand-constructed mapping oracle after retirement; default-route byte/report/UI/saved-rule regression; no direct firmware Golden, physical-map, processor, CRC, or firmware-support claim | `v0.9.5` | retired in `a9a65b49` (`refactor(general-merge): route default workflow through V2`) |
| `CompositionProfileCompiler` legacy authority | No production caller remains. Exact NT51917/NT51919 aliases, NT51928 non-NB partial alias, NT51920, NT51923, NT51926, NT51927, NT51929, NT51930, NT51931, NT51932, NT51950, and NT51951 CtrlRAM shapes plus NT51926 single/full-Flash/file-backed DP-only General Replace route through trusted V2 executable candidates | All non-exact CtrlRAM and General Replace shapes fail closed | `v0.9.9` | production compiler implementation and both callers removed without support promotion |
| Legacy compiled-composition identity, compilation authority, and runtime-executable admission | None. Preview, Build, Report, input classification, and capability binding admit only the typed V2 compiled composition | Exact fingerprint/report/golden parity; Domain/Application/Bootstrap tests; architecture exclusion of legacy creators and eligibility | `0.10.x` | retired by issue #196; `LegacyCompiledCompositionIdentity`, `CompositionCompilationAuthority`, legacy factories, and alternate eligibility branches are physically removed without byte or support change |
| Per-IC C# built-in bundle and workflow registration literals | None. Build, runtime, capability inventory, General Replace Saved Rule routing, support projection, and release packaging consume `profiles/built-in/package-trust-index.json` | Strict schema/hash/version validation, route uniqueness, unchanged compilation fingerprints/reports, release closed-allowlist dry run | `0.10.x` | retired by issue #196; generic Bootstrap projections remain adapters over immutable package data, not another authority |
| Static `TpFlashMapCatalog` facts and `IcMetadataFacade` compatibility projection | Static facts and the forwarding facade have no consumers. `BuiltInTpFlashMapCatalog` still loads/queries hash-pinned `flash-map.json` for CtrlRAM/General Replace | Resolved V2 map/profile facts supply every remaining map-query caller without copied firmware semantics | after per-workflow evidence | static C# region/base-shape authority and `IcMetadataFacade` retired in v0.9.9; retain only the config query adapter until CtrlRAM/General V2 cutover |
| Static `LegacyCombinerPostbuildCatalog` declarations | None. Bootstrap loads the same typed runtime profiles from the SHA-256-pinned `profiles/built-in/ctrlram-postbuild-v2/catalog.json` data authority | Exact profile/branch/command/block parity, strict unknown-field and argument validation, unchanged staged runner tests | `v0.9.9` | retired; the Legacy Combiner 1.13.0 EXE, typed runtime model, planner, and constrained runner remain approved exceptions. R3 golden/owner gaps still gate support promotion, not this support-neutral data move |

## v0.9.8 inventory result

The 2026-07-17 production-caller audit retired the static TP flash-map C# facts
without changing runtime routes. Architecture exclusions still prove that
every row already marked retired is absent from production.
`CompositionProfileCompiler` and both residual Workbench callers are removed.
Exact evidence-backed CtrlRAM cases route through their trusted V2 executable
candidates, as does the NT51926 single/full-Flash/file-backed DP-only General
Replace slice. Locked output/process/report evidence remains; no cutover
promotes support. Every other CtrlRAM or General Replace shape fails closed.
The forwarding
`IcMetadataFacade` is now absent;
number selection and version-based postbuild choice converge at the existing
Workbench catalog projection without a second model. The config-backed map
query still serves CtrlRAM/General Replace planning and UI projections until
its listed direct V2 parity evidence exists.

`RemainingCompatibilityAuthoritiesHaveClosedProductionCallerSets` now locks
the `CompositionProfileCompiler` production caller set at zero and the
remaining `BuiltInTpFlashMapCatalog` caller files, while forbidding any
`IcMetadataFacade` reintroduction. Static
`LegacyCombinerPostbuildCatalog` production callers are forbidden. Any new compatibility caller is an architecture
failure; each removal must update the allowlist in the same reviewed migration.
The v0.9.9 ADR 0013 amendment also retired the unbound TP binary root/category
projection and its former flash-map caller while preserving every emitted
header/report semantic.
General Merge default capacity now comes only from its compiled Standard Merge
V2 registration; the unreachable TP flash-map fallback has been retired.
Blocked Replace reports no longer project legacy DP operations from a TP map:
supported DP execution already owns its plan in V2, while unsupported DP,
General preflight failure, and unknown mode stay issue-only and fail closed.
The NT51926 V2 candidate compile boundary is also locked against all four
compatibility authorities. Its next removable caller is therefore the current
CtrlRAM Workbench compiler route, not the candidate compiler. That runtime
change remains blocked on the independent expected output and firmware-owner
review recorded below; this test phase does not route or promote the candidate.

This audit does not change the Legacy Combiner exception. The data-authority
move preserves the exact 1.13 command, staging/read/write authority, and runtime
route; full-output golden evidence and firmware-owner review still gate support.

The per-consumer replacement conditions, measured deletion surface, retirement
order, and every currently known R3 owner-evidence gap are recorded in the
[v0.9.9 legacy retirement evidence inventory](v0.9.9-legacy-retirement-evidence.md).
That inventory records the completed static-catalog deletion and the remaining
compiler/map/facade cutovers.

## Non-targets

`FirmwareConfigMetadataReader` is not a legacy retirement target. It is the
current canonical runtime reader: every FW Config value comes from the unique
NVT Backup at terminal `T - 0xFFF`, with no primary-address fallback.

## Code-size guardrails

- A migration must delete an exactly replaced definition in the same milestone
  or add a matrix row explaining why it remains.
- New IC facts belong in a manifest-pinned profile bundle and shared catalog
  only when genuinely family-wide; do not add per-IC executors or subclasses.
- Do not add a second executor, compiler, loader, schema hierarchy, or
  adapter layer merely to bridge a migration.
- Historical scope: in v0.9.7 and v0.9.8, production C# and XAML were
  measured by the aggregate, duplication, and partial-type limits in
  [the v0.9.8 code-size policy](v0.9.8-code-size-policy.md), from a `v0.9.7`
  baseline of 60,237 nonblank lines. The current size rule is
  [ADR 0080 item 17](../adr/0080-governance-reset.md#size-and-agent-instructions)
  as amended by
  [ADR 0093](../adr/0093-source-size-shared-evaluation-and-retirement.md).
