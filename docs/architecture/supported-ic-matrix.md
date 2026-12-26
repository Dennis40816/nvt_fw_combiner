# Supported IC / Workflow Matrix

## NT51925 unverified candidates for NFC 1.2.2 (owner direction 2026-10-14 01:20; PR4b, 2026-10-28)

[ADR 0084](../adr/0084-restore-nt51925-standard-merge-and-ctrlram-replace.md)
opens nine NT51925 routes with `Available` authoring, `Candidate` publication
and `ContractOnly` evidence: one Standard Merge and eight CtrlRAM Replace.
For current totals, count `routes` and distinct `icId` values in the
[capability policy](../contracts/canonical-capability-policy-v1.json).
For each selector, filter by `workflowId` and `authoring.value = available` first.
NT51925 owns isolated maps and families. Removing the NT51926
candidate changes the IC tree and Customized Merge parent identities. Saved Rule inspection in
1.3.0 matches the exact parent after [rename compatibility](../contracts/saved-composition-rule-v2.md#exact-parent-binding). NT51920, NT51930 and NT51931
remain retired; NT51925 has no AB Merge, Customized Merge or DP
Replace registration. Build requires valid inputs and runtime dependencies.

| NT51925 workflow | Declared geometry / applicability | Execution and evidence gate |
| --- | --- | --- |
| Standard Merge | TP `[0,0x30000)`, forbidden gap `[0x30000,0x3D000)`, Customer Info `[0x3D000,0x3E000)`, DP `[0x3E000,0x40000)` in `flash`; no topology selector | Authorable unverified candidate; Application retains `_UNVERIFIED`. Promotion blockers remain. |
| CtrlRAM Replace | `[1.0.0,2.0.0)` / `[2.0.0,+infinity)`, Single / Cascade (two or three ICs), `0x30000` TP-work / `0x40000` full Flash | Authorable unverified candidate; static `nt51925-ctrlram-replace_UNVERIFIED.bin`, no override. Promotion blockers remain. |

Common FW below 2.0.0 uses the 1.x map; from 2.0.0 it uses the 2.0.0 map.
The `1.4.1` in processor id `nfc.nt51925.ctrlram-postbuild-fw1.4.1` and the
`...-fw141-...` profile ids is naming only and serves `[1.0.0, 2.0.0)`;
these ids are unchanged. Separately, golden coverage: FW version less than
or equal to 1.4.1. This coverage statement is not the map boundary.

An owner-certified official output is an evidence level, not a support
upgrade. A certified no-op case may be described as byte-for-byte equal to the
official output only after its same-package check is recorded. No NT51925 no-op
case is recorded yet; the private same-package checks are pending. Single-chip
and 3-IC remain
unverified. The 256 KiB Replace input shape has no official before/after file.

Since the owner decision of 2026-11-28 (9b, 9c), the FW 1.x Cascade CtrlRAM
Replace also replaces the second IC (S0) Normal CtrlRAM and lets the Legacy
Combiner write only the two S0 header CRC fields, 0x11C and 0x1FC. On the
private V1 sample the TP-work output equals the official NewTPFW byte for byte
in a local host run. This is not a recorded Golden case yet. The 256 KiB input
shape and 3-IC remain unverified. The route stays a `Candidate`. See ADR 0084.
These evidence distinctions do not change `Candidate/ContractOnly` policy.
The 2.0.0 Single layout has no DIFF CtrlRAM; `[0x27A00, 0x2A200)` in TP flash
stays unmapped and write-forbidden.

The FW 2.0.0 Replace output has four known differing CRC words:
`[0x1C,0x20)`, `[0xFC,0x100)`, `[0x2E99C,0x2E9A0)` and
`[0x2EA7C,0x2EA80)`. The root cause is known: official postbuild runs Combiner
twice from zeroed CRC fields; NFC Replace starts from the post-built reference.
This is a known difference bound, never a passing parity result.

All `map`, `golden` and `human-review` blockers remain. Support promotion,
integration and release retain independent evidence, write-range audit and
firmware-owner gates. The evidence intake instructions are
[Standard Merge](../../testdata/golden/owner-handoff/standard-merge/nt51925/CASE.md)
and [CtrlRAM Replace](../../testdata/golden/owner-handoff/ctrlram-replace/nt51925/CASE.md).
The canonical policy remains the in-app Support Matrix source. Dated support
and retirement statements below describe their historical catalogs; PR4b is
the NT51925 candidate-authoring amendment.

History before PR4b, kept as recorded. Its route-state statements are superseded by PR4b.

**Owner data received (2026-10-08).** The owner supplied a private NT51925
data set. It sits in the private asset repository, not in this repository. It
holds postbuild flows, map headers and sample images, but no independent Golden
output yet. Three results are public:

- The data set holds a layout that is consistent with the provisional TP and
  DP geometry above. The owner has not yet confirmed the production layout, so
  the geometry stays provisional. The CtrlRAM region positions copied from
  NT51926 stay unconfirmed.
- On 2026-10-08 the legacy Combiner delivered with the data set and the legacy
  Combiner 1.13.0 pinned in this repository at that time gave byte-identical output on the
  samples that were checked. Neither build checks the chip, so this is not
  NT51925 support evidence. The sample identities, the sample count and the delivered Combiner hash are kept in the private repository and are not in a public manifest yet. Until they are, treat this as an unverified observation that no one can reproduce from this repository.
- No route state changes. All nine NT51925 routes stay `Candidate`,
  `ContractOnly` and blocked until every gate in ADR 0084 passes.

Owner scope decisions (relayed 2026-10-08):

- First scope is Standard Merge only. The eight CtrlRAM Replace routes above
  are deferred until the owner supplies Golden cases, expected in the week of
  2026-10-12. The declarations stay in place, and every other gate in ADR 0084
  still applies. The 2026-10-14 amendment of ADR 0084 proposes to supersede
  this deferral. It is not accepted.
- The owner plans to support different layouts by Common FW version, with a
  first boundary at `2.0.0`. No support is claimed. The owner has not yet given
  production values for these layouts. No code selects a TP map by Common FW
  version today. That needs new implementation, and it needs an amendment of
  ADR 0084. The postbuild profile choice already uses the Common FW version: it
  takes the highest profile that does not exceed the firmware version.
- The TP Overview entry follows NT51926: `Single` and `Cascade`. A cascade
  holds up to three ICs. How a three-IC cascade maps to the generic Cascade
  plan is not yet proved.

This document separates exact-route publication from evidence kind and release
readiness. Catalog `1.17.0` retains the 2026-08-25 owner decision: all 64 exact
Standard Merge, AB Merge, and CtrlRAM Replace routes are `Supported` and
ordinary authoring is `Available`. This is the current support claim for those
exact routes. It does not waive a route's honest `ContractOnly` evidence,
firmware/release-owner review, package/signing, or clean-machine smoke. The
canonical manifest cross-links all 79 surviving policy routes exactly after
the owner-approved `1.1.10` DP Replace retirement. Four additional AB routes
remain candidates. Local verification and remaining integration gates are
recorded in the [delivery checklist](../ui/v1.1.10-delivery.md); inventory is
not release approval. `Unknown` never means `None`.

Older dated `support-neutral`, `candidate`, or `function-open` statements below
are retained as evidence history. Current exact-route policy and the
`1.1.10` retirement supersede conflicting runtime statements below.

> **0.10.x target scope:** NT51920, NT51925, NT51930, and NT51931 are retired
> production capabilities under `SPEC.md`, ADR 0042, and #221. They have no
> selector, route, registration, package entry, or Support Matrix publication
> row. Explicitly labelled historical notes below preserve provenance only and
> cannot act as admission or migration authority.

v0.9.12 admission correction: [ADR 0030](../adr/0030-production-firmware-admission-without-golden-hashes.md)
supersedes the older `reference-SHA`, `full-reference-SHA`, and "SHA as build discriminator" wording
retained in evidence-history cells below. Golden input/output hashes continue to lock regression
fixtures and parity claims, but production firmware inputs are admitted by typed profile facts and
must not be accepted or rejected by comparison with a golden whole-file hash.
[ADR 0031](../adr/0031-ctrlram-profile-intervals-and-build-plan-authority.md) likewise supersedes
exact PID/version/count route wording retained in evidence-history cells: requested IC selects the
owner-declared family, effective Common FW intervals select among multiple runtime profiles, and
Number selects an owner-provided typed plan. The pre-#221 compatibility
baseline's 31 modeled runtime interval/plan pairs,
including NT51928 non-NB single/2-chip/3-chip and NT51950/NT51951 single/cascade, have trusted V2 routes;
fixture metadata remains report evidence and never narrows that production population.

Current owner priority as amended on 2026-09-20:

- retire the DP Replace experience in `1.1.10`, including its dedicated
  UI/CLI, services, compiler admission and packaged profiles; preserve shared
  DP/LDC/TP facts, metadata, historical reports and the common Replace engine;
- retain the 63 supported exact Standard Merge, AB Merge, and CtrlRAM Replace
  routes as `Supported` and `Available`, while one additional AB cascade route
  remains a candidate; do not rewrite weaker evidence into direct Golden evidence;
- include the `v0.9.15` AB runtime/UI/CLI function for NT51919/NT51929/NT51932 under the fixed no-processor plan, NT51950 through explicit `1 IC`/`Cascade` selection, and selector-free NT51951; missing direct golden evidence remains visible release-certification debt rather than a function gate;
- include NT51950 and NT51951 normal Merge with the confirmed DP Perspective TP replace range `0x0A000-0x36FFF (len 0x2D000)`; owner golden fixtures are recorded and firmware-owner sign-off remains required;
- require Replace UI to collect IC num before profile-specific regions are shown. ICs with only single/cascade choices use text labels; ICs with three or more concrete choices such as NT51917/NT51927/NT51928 use numeric count selection, optionally with an Other/custom path later;
- expect CtrlRAM Replace CRC/header recalculation through approved legacy `combiner.exe` postbuild sequences.

Owner release decision as of 2026-07-21: `v0.9.11` is support-neutral and does
not promote any row below. Existing authoring availability and evidence stages
remain unchanged. Direct golden or firmware-owner gaps continue to gate future
promotion of the selected IC/workflow, but they are not blanket blockers for
the support-neutral `v0.9.11` release.

The per-IC Merge/Replace flowchart reference is [`ic-workflow-flowcharts.md`](ic-workflow-flowcharts.md). When adding a new IC workflow, follow [`adding-ic-merge-replace-workflow.md`](adding-ic-merge-replace-workflow.md). Update both documents together when IC workflow status changes.

The active 0.8.0 cleanup goal and milestone acceptance criteria are tracked in
[`0.8.0-goal-and-acceptance.md`](0.8.0-goal-and-acceptance.md). New IC support starts from admitted IC declarations and an exact route in `canonical-capability-policy-v1.json`, then updates only the relevant flash-map, TP header, postbuild, evidence, test, and documentation rows.

## Availability, evidence, and IC-family vocabulary

Workflow availability and golden verification are separate axes:

- **Golden verified** means direct or owner-approved fact-scoped parity is recorded. It is not a product-support promise.
- **Evidence open** means the executable/safety contract exists and authoring remains available, while direct golden or firmware-owner review is still open. A missing golden alone does not ban the workflow.
- **Not available** is reserved for a workflow whose executable profile, ranges, processor authority, or typed plan has not been declared. Its UI badge must expose the reason and opening condition on hover.

Owner-declared family facts are typed in the resolved canonical map's `FamilyRelationships`; they never expand executable ranges by themselves:

| Family | Members | Relationship and reusable scope |
| --- | --- | --- |
| `nt51927-family` | NT51917, NT51927 | Perfect symmetric relationship across the owner-declared family facts. |
| `nt51927-family` | NT51927, NT51928 | Partial symmetric relationship for Replace; LDC differs and NT51928 NB is excluded. |
| `nt51929-nt51932-family` | NT51919, NT51929, NT51932 | Perfect symmetric relationship for the declared facts; NT51932 still owns its distinct cascade product path. |

## Shared memory-map facts after DP Replace retirement

Standard Merge, CtrlRAM Replace and Customized Merge retain canonical IC
memory-map facts independently of the retired DP Replace experience.
Canonical full-image metadata views and explicit family disclosure bindings
preserve inspection, DPCMI and Perfect-family behavior without a DP runtime
registration. The common compiler still lowers admitted Replace plans through
the same planner/executor; an old DP profile cannot mint an executable artifact.
The historical contracts below do not authorize a replacement DP route or
CtrlRAM AB writes. See [ADR 0005](../adr/0005-replace-personas-and-general-mapping.md).

Historical DP Perspective input contract for NT51950/NT51951, retired in `1.1.10`:

- the UI calls `reference-base` **Reference FlashCode**, not `base.bin`;
- it must be one complete final Standard/Normal Merge `.bin` for the same selected IC and exactly one declared capacity: `0x40000`, `0x80000`, or `0x100000` bytes;
- the DP replacement is a DP/FlashCode-shaped `.bin` no larger than that reference capacity; a shorter input is padded with `0x00`, while an oversized input is rejected;
- the output clones Reference FlashCode, replaces the declared full DP container, then restores the reference TP range. The existing owner rule keeps customer information from the replacement DP image.

A same-capacity complete Standard/Normal FlashCode was a valid *shape* for that DP replacement slot; parity/support claims remain limited to its recorded historical evidence. CtrlRAM AB FlashCode input requires an AB-specific profile-declared artifact shape/extractor and explicit A/B bank, header-copy, preserved-range, and Legacy Combiner rules. Normal FlashCode offsets must not be guessed or reused for AB input.

Historical pre-#221 evidence recorded a different NT51930 profile over a
canonical 256 KiB Standard Merge map:

- Reference FlashCode is one complete same-IC Standard/Normal Merge output of exactly `0x40000` bytes;
- the replacement is a same-IC DP/FlashCode-shaped BIN containing the complete canonical DP range `[0x0000, 0x6000)`; `0x40000` is the expected outer-container length, any other length that still covers this range produces the declared warning, and shorter input is rejected;
- the output clones Reference FlashCode and replaces only `[0x0000, 0x6000)`. The gap `[0x6000, 0x7000)` and TP `[0x7000, 0x40000)` remain byte-for-byte from Reference FlashCode;
- the retired executable V2 safety contract and deterministic full-output
  oracle remain immutable characterization evidence only; they do not make
  authoring available.

The historical v0.9.11 Gen Flash DP Replace profiles cloned an exact Reference FlashCode and had only these canonical write ranges:

- NT51917/NT51927: DP `[0x3C000, 0x40000)` in a `0x40000` base;
- NT51919/NT51929/NT51932: DP `[0x00000, 0x06000)` in a `0x40000` base;
- NT51923/NT51926: DP `[0x3E000, 0x40000)` in a `0x40000` base; and
- NT51928 non-NB: one capability resolves `0x40000` without LDC or
  `0x80000` with LDC `[0x40000,0x62000)`. DP/Initial Code, TP, and LDC
  section sources are address-bearing views; Reference is an exact complete
  container variant.

All bytes outside those ranges remained from Reference FlashCode. The DP/LDC profiles were isolated from the Standard/Customized Merge bundle identities, and the all-IC self-replacement regression required complete output byte/SHA equality to the applicable owner-provided Standard Merge control. NT51917 and NT51919 used only their recorded fact-scoped aliases. These controls remain historical evidence and do not admit a current authoring route.

## Current inventory and admission

| Area | IC coverage | Source of truth | What this currently means | Not enough for 1.0 until |
| --- | --- | --- | --- | --- |
| IC support exposure | NT51917, NT51919, NT51923, NT51925 (candidate), NT51926, NT51927, NT51928 non-NB, NT51929, NT51932, NT51950, NT51951 | exact routes in `canonical-capability-policy-v1.json` joined to compiled capabilities | Catalog `1.26.0` has 95 Available routes; publication is 62 Supported, 23 Candidate, nine Internal and one TestOnly. Nine NT51925 Standard/CtrlRAM routes are Available/Candidate/ContractOnly and retain `_UNVERIFIED`. The canonical manifest supplies the exact 95-route evidence join. | Independent evidence, firmware-owner review and release gates remain required. |
| Standard Merge profiles | NT51917, NT51919, NT51923, NT51926, NT51927, NT51928, NT51929, NT51932, NT51950, NT51951 | admitted IC declarations plus `IcRuleCompiler` | All 13 exact routes are supported. Evidence is seven Direct Golden, two Approved Alias, three Synthetic Oracle, and one Contract Only. NT51950 has exact maps for DP input sizes `0x40000`/`0x80000`/`0x100000`, and NT51951 for `0x80000`/`0x100000`. A DP of another length that still covers the required views uses the `256k` (NT51950) or `512k` (NT51951) layout as a template and reports `DP_NONSTANDARD_SIZE_WARNING`. Both output the length of the longest DP or TP file, copy DP first, overwrite TP `0x0A000-0x36FFF (len 0x2D000)`, then overwrite selected NT51951 LDC ranges without conflict failures or warnings. Customer info stays DP outside the declared LDC copies. NT51925 has one separate Standard Merge route that is Available/Candidate/ContractOnly, authorable as unverified with `_UNVERIFIED` output names; it is not one of the 13 supported routes. | Publication and exact evidence cross-link are closed; weaker evidence remains visibly weaker, and release still requires firmware review, final verification, and release-owner approval. |
| AB Merge function | NT51919, NT51929, NT51932, NT51950, NT51951 | admitted IC AB rule bindings, exact canonical policy routes and the shared Application runner | Six exact AB routes comprise five supported routes and one candidate. Their current policy evidence is Direct Golden for NT51929 fixed, Approved Alias for NT51919 and NT51932 through the NT51929 fact scope, and Contract Only for NT51950 `1 IC`, NT51950 `Cascade` and selector-free NT51951. Evidence is one decision per exact route and does not record Dummy DP mode. Dummy DP evidence stays in the Dummy DP handoff document. Every AB profile declares its A/B CMI read regions; production naming and UI projection read only the compiled map and have no GenFlash catalog fallback. The canonical 950/951 route copies the complete exact-length DP AB image, projects TPA/TPB from the shared TP-native window, relocates TPB DIFF by the resolved `+0x40000` or `+0x80000` instance delta, materializes a private A/B Combiner image, and imports only the verified B ILM/DLM/CRC fields. It never backfills a whole bank into the DP-seeded output. TP metadata validates topology but never selects it; TP version/PID/Common FW are report/naming facts, not selectors. Short TP prefixes block; longer TP inputs retain ignored-tail provenance, and only the declared prefix has execution authority. A warning requires an explicit rule for the selected slot, not length alone. | The changed NT51950 cascade geometry has a new Candidate identity; the former Supported identity is retired. Desay special runtime routes and Common exact-two override are disabled/removed; labels remain and both formats share the applicable Common map. The Normal AB map holds 512 KiB for NT51950 single and 1 MiB for NT51950 cascade and NT51951. A longer DP is kept in full, sets the output length and reports `DP_NONSTANDARD_SIZE_WARNING`; a DP that cannot cover both banks is refused. Missing direct Golden alone does not revoke other unchanged support. The exact evidence join is closed; release still requires firmware review of declared map/postbuild authority, packaged EXE smoke, final clean verification, and release-owner approval. |
| TP flash-map catalog | NT51917, NT51919, NT51923, NT51925, NT51926, NT51927, NT51928 non-NB, NT51929, NT51932, NT51950, NT51951 | `flash-maps` built from `profiles/ic-targets/` by `scripts/ic_targets.py` plus `BuiltInTpFlashMapCatalog` | UI can display DP, CtrlRAM, customer-info, IC-count visibility, and declared TP/full-Flash base shapes from current evidence. Static C# range facts are retired. | Every released workflow maps these rows through profiles, compiler checks, report evidence, and direct TP/full-Flash parity. |
| CtrlRAM postbuild command catalog | NT51917, NT51919, NT51923, NT51926, NT51927, NT51928 non-NB, NT51929, NT51932, NT51950, NT51951 | embedded [`disclosure-postbuild.document-json`](../../profiles/ic-targets/documents/nt51950-diffdlm-policies.json), named by `profiles/ic-targets/nt51950.compat.yaml`, trusted V2 route bundles, Combiner `1.14.0` | All 44 exact CtrlRAM routes are supported. Nineteen exact route variants use a shortened `tp-work` map; a typed TP artifact that already spans the complete image capacity instead reuses the capacity-matched map without becoming FlashCode. Evidence is 19 Direct Golden, five Approved Alias, and 20 Contract Only. Production admission is IC + effective Common FW interval (only when multiple profiles exist) + typed IC Count plan; PID, filename, exact fixture version/count, and whole-file SHA are report/regression facts only. Shortened TP and larger full-Flash bases remain separate exact-capacity routes even though their effective CtrlRAM/TP range is identical. All four NT51950/NT51951 TP-only variants are **Pending Test** for independent TP-only expected output: NT51950 cascade currently has Approved Alias evidence, while NT51950 single and NT51951 single/two-IC remain Contract Only because their owner full-Flash prefixes contain DP-origin bytes. NT51925 has eight separate CtrlRAM Replace routes from its own candidate bundle that are Available/Candidate/ContractOnly, authorable as unverified with the static `_UNVERIFIED` output name; they are not among the 44 supported routes. | The manifest's exact 44-route evidence join is closed; release still requires current packaged Combiner trust/smoke, firmware review of weaker-evidence routes, final verification, and release-owner approval. |
| AB CtrlRAM Replace candidate | NT51919, NT51929, NT51932, NT51950, NT51951 | Existing trusted AB maps join the same IC existing Single or Cascade full-Flash CtrlRAM profile through one Profiles admission and bank compiler | Ten exact member/shape routes remain Candidate/Contract Only. The six Perfect-family routes retain their reviewed 4 KiB Backup/DIFF contract. Four Partial-family routes use the existing 0x780 Backup at 0x36000, exact native 1/2 count, B address normalization, local postbuild and AB B-Header finalizer. NT51950 Cascade publishes only its 0x40000 local prefix and retains the bank tail; unselected banks stay unchanged. No AB CtrlRAM page profile was added. | Independent complete-output AB CtrlRAM Golden, firmware-owner CRC/write-range approval, final exact-source verification and integration gates block release promotion. |
| Production Replace profiles | CtrlRAM Replace | Canonical capability catalog, focused authoring/planning/execution adapters and hash-pinned FlashMap/Postbuild configuration | DP Replace dedicated runtime and packaged profiles are retired. Canonical full-image views, explicit family disclosure, DPCMI and shared reference-clone lowering remain independently owned. Historical DP Report/History identities remain readable. | Verify surviving workflows against the actual candidate; retirement does not certify CtrlRAM AB Replace or waive firmware-owner, Golden and release gates. |
| Customized Merge workbench | Catalog IC ids for selection only; no IC-specific support claim | `CompositionExecutionAdapter.RunGeneralMergeAcceptedSessionWithProgressAsync`, `customized-merge` CLI, Merge page Customized mode, `saved-rule` CLI | Customized Merge initializes one caller-authored positive output capacity with a typed `0x00..0xFF` fill byte (`0xFF` only when omitted), then compiles explicit source-start/target-start/length mappings as `CopyRange` operations through the shared composition planner. It supports Preview/Build from CLI and UI, rejects target overlap and out-of-bounds ranges, writes structured reports, and never invokes postbuild. The `customized-merge` command requires `--size` and explicit `--mapping` values. `run` builds a script-free Saved Rule 3.0 with explicit slot bindings. `saved-rule validate` and `saved-rule mappings` inspect v2 documents against the current exact parent and reject v1 with migration guidance. | Saved-rule promotion into normal workflows, UI Saved Rules, owner-approved reusable Customized Merge policies, and any future postbuild-dependent variant must be separately reviewed. |

## AB support, direct-golden debt, and release progress

The 2026-08-25 policy published six exact AB routes as `Supported` and
`Available`; current catalog `1.17.0` retains those six and four additional
candidate routes. The following dated ledger records the six original cells;
current policy evidence for the six AB Merge routes is stated in the AB Merge function row of the support table, and the four additional candidate routes remain `ContractOnly`. `Function open` in the historical table means the reviewed runtime
profile is selectable in UI/CLI and reaches the shared Application executor; it
is no longer the publication ceiling. A missing direct Golden remains an
honest evidence debt and cannot be rewritten from an alias or synthetic case.
It does not revoke the owner support decision, but it remains relevant to the
independent R3 map/processor/topology and release review.

| AB IC/topology evidence cell | `0.9.15` function state | Direct AB golden | Remaining non-golden authority |
| --- | --- | --- | --- |
| NT51919 fixed perfect-family route | Open | Missing; uses approved NT51929 fact scope | Support certification review only. |
| NT51929 fixed perfect-family route | Open | Present | Support certification review only. |
| NT51932 fixed perfect-family route | Open | Missing; uses approved NT51929 fact scope | Support certification review only. |
| NT51950 `1 IC` route | Open | Supplied: formal intake/certification closure pending | Firmware-owner approval of the exact staged Combiner sequence. |
| NT51950 `Cascade` route | Open | Missing | Direct vector plus firmware-owner approval of the exact map/postbuild route. |
| NT51951 selector-free route | Open | Missing | Direct vector plus firmware-owner approval of its exact map/postbuild route. |

| Historical six-cell progress (2026-08-25) | Calculation | Recorded value |
| --- | --- | --- |
| AB function availability by target IC | 5 open ICs (NT51919/NT51929/NT51932/NT51950/NT51951) / 5 planned AB ICs | **100.0%** |
| Direct AB-golden coverage | 2 present cells (NT51929 fixed, NT51950 `1 IC`) / 6 planned IC/topology cells | **33.3%**; **4 missing** |
| Direct AB-golden debt | 4 missing cells / 6 planned IC/topology cells | **66.7%** |
| `0.9.15` delivery checklist | 5 completed local slices (function opening, output naming, TPA/TPB identity inspection, silent perfect-family reconciliation, and delivery-to-review evidence) / 5 local slices | **100.0%**; external golden, firmware-owner, independent-review, packaging, and release-owner gates remain open. |
| AB publication support | 6 supported exact routes / 6 planned IC/topology cells | **100.0%** by the 2026-08-25 owner decision; evidence kind remains separate. |
| AB release-certification closure | 0 cells with every external release gate closed / 6 planned IC/topology cells | **0.0%**; local support policy does not self-approve firmware, package, signing, or release-owner gates. |

The four missing direct AB golden cells are NT51919 fixed, NT51932 fixed,
NT51950 `Cascade`, and selector-free NT51951. These counts are AB Merge only;
Standard Merge, DP Replace, and CtrlRAM evidence are not substituted into this
ledger.

## First-sample gap priority

| Priority | Gap | Current state | Needed before `v1.0.0` |
| --- | --- | --- | --- |
| P0 | Support matrix lock | Closed by catalog `1.10.0`: all 64 exact Standard/AB/CtrlRAM routes are Supported + Available; DP remains Internal + Unavailable and General keeps its current internal/test-only states. Manifest `1.1` cross-links all 89 routes exactly. | Keep the independent denominator, route-evidence join, and policy hash pins green through release. |
| P0 | Standard Merge golden closure | Golden-backed canonical V2 profiles are executable; the recorded NT51950/NT51951 owner golden outputs from `merge_bin.7z` are covered; NT51917/NT51919 are executable owner-confirmed aliases and are tested against NT51927/NT51929 golden bytes. NT51950/NT51951 V2 also retain legacy byte parity for all declared capacities. | Firmware-owner sign-off for every released Standard Merge profile; direct owner samples for an additional 950/951 capacity if it is selected for release, and optional direct NT51917/NT51919 alias samples if desired. |
| P0 | DP Replace production closure | All ten selectable ICs have executable trusted V2 profiles, profile-derived UI/CLI slots, canonical range tests, and full-output same-build controls. NT51928 uses one Reference-resolved `0x40000`/`0x80000` capability and an applicable Initial Code/LDC selection group. NT51950/NT51951 retain their deterministic capacity oracle and archived comparison; other routes remain Evidence open in the catalog. | Firmware-owner release/support selection, ADR 0045 section-source migration, and any independently required direct DP Replace output packages. NT51928 NB remains outside this admission. |
| P0 | CtrlRAM Replace production closure | UI slots, memory layout, staged legacy Combiner execution, postbuild command trace, CLI multi-slot input, and private fixture handoff exist. | Private golden outputs, firmware-owner parity review, and promotion from workbench execution to released support claim. |
| P1 | Customized Merge production closure | Customized Merge v1 can run ad hoc explicit source-to-target mappings over a blank output from CLI and UI without postbuild. The CLI inspects Saved Rules and builds script-free 3.0 rules. | UI Saved Rules, normal-workflow promotion, final policy UX, and owner-approved reusable mapping evidence before support-style claims. |
| P1 | Unified workflow data model | Merge uses executable profiles; Replace still mixes synthetic profiles, workbench-specific planning, and flash-map facade data. | `0.6.0` should evaluate a unified profile/template/catalog model so UI, CLI, and tests call the same runner contracts. |
| P1 | Report/history completeness | Preview/Build report modal exists; first-peak errors, save flow, output artifact path display, local persistent report history, single-entry deletion, persisted audit metadata, structured operation evidence cards for status, overlap, normalized ranges, processor/tool id, read/write ranges, and refresh argv exist. Report issues now carry schema-level severity, known truncation diagnostics render as warnings rather than blocking issues, and Build automatically runs validation/report generation without a separate manual Preview gate. | Finish support-ready audit review and visual polish. |
| P1 | Settings persistence/readiness | Settings surface is catalog-backed; theme, strictness, language, and report history persist locally. `Warn only` is recorded as a UI preference but firmware gates still fail closed. | Define any future execution-affecting setting through Application contracts before it can change Preview/Build behavior; continue polishing support-status readiness. |
| P2 | Deferred workflows | AB is function-open for NT51919/NT51929/NT51932/NT51950/NT51951 but all certification and release gates remain open. UI Saved Rules, General profile promotion, and future REG Replace remain deferred. | Close each AB cell's firmware-owner/golden/release gate independently; do not treat function availability as promotion. |

## Owner validation package needed

- NT51917/NT51919 Standard Merge: owner confirmation is recorded as NT51917 -> NT51927 and NT51919 -> NT51929; direct IC-specific samples are optional audit evidence rather than an exposure blocker.
- NT51950/NT51951 Standard Merge: canonical V2 map/plan/runtime golden tests cover the owner NT51950 `0x40000` and NT51951 `0x80000` DP cases, with TP input covering `0x0A000-0x36FFF` and customer info preserved from DP. Legacy/V2 parity covers all five remaining declared IC/capacity combinations. Direct owner golden evidence for the other combinations remains required if any is selected for release exposure.
- NT51950/NT51951 DP Replace: the 2026-08-02 owner decision requires replacement length to exactly equal the selected `0x40000`, `0x80000`, or `0x100000` base capacity. Exact-pair execution restores TP from base and keeps customer info from replacement DP; shorter and larger inputs fail closed. The older short-input public hashes remain immutable historical migration evidence and no longer authorize production padding. Direct hardware golden is still missing.
- CtrlRAM Replace per released IC/mode: base firmware, per-region CtrlRAM replacement BINs, expected final output after Combiner postbuild, Combiner version/tool binding, command order, declared read/write ranges, allowed diff ranges, and FWConfig Common FW version when an IC has multiple postbuild categories.
- IC aliases/counts: NT51928/NT51929/NT51951 alias behavior and NT51928 NB exclusion are owner-confirmed.

| IC | Standard Merge | AB Merge | Replace planning | Integrity evidence | Current evidence | 1.0 status |
| --- | --- | --- | --- | --- | --- | --- |
| NT51917 | canonical V2 Standard Merge route; map-bound alias of NT51927 | no evidence | DP Replace plus one `[1.0.0,infinity)` CtrlRAM profile with single/2-chip/3-chip plans | The three TP plans retain NT51917 processor/staged identity and have 7/10/13-command regression controls. Exact versions, PIDs, and hashes identify fixtures only. | owner perfect-family confirmation + direct NT51927 fixtures + separate hash-pinned alias profiles/bundle + V1/V2 full-byte, argv/read-write/report/input-immutability parity | Standard and all full/TP CtrlRAM routes are Supported; single is Approved Alias and multi-IC remains Contract Only. |
| NT51919 | canonical V2 Standard Merge route; map-bound alias of NT51929 | fixed `0x80000` route through the owner-approved NT51929 fact scope | DP Replace plus one `[1.0.0,infinity)` CtrlRAM profile with single and bounded `2–8` cascade plans | AB uses the exact six-operation no-processor plan; CtrlRAM single regression uses the NT51929 family with NT51919 processor identity. Cascade compiles `N-1` records from `0x2D100`, writes each `0x0B90` DLM prefix, preserves each `0x0870` NF tail and every inactive record, and authorizes DLM CRC `[0x7128,0x7144)`. Postbuild-owned FWConfig Backup placement is checked against the count-derived aligned expectation. | owner perfect-family confirmation + direct NT51929 AB golden/fact scope + manifest-pinned NT51919 profiles; independent final firmware/release review remains | Standard, AB, and both CtrlRAM routes are Supported; Standard/AB/single CtrlRAM are Approved Alias and cascade is Contract Only. |
| NT51923 | canonical V2 Standard Merge route | no evidence | DP Replace plus one `[1.0.0,infinity)` CtrlRAM profile with single and generic cascade plans | Single and cascade-3 owner cases each reconstruct the reference and run registered Combiner 1.13.0 with two ordered `CRC_Enable` commands. Exact Common FW, PID, hash, and count identify regression fixtures only. | owner DP/TP/physical inputs and expected outputs + trusted V2 profiles + V1/V2 parity + argv/read-write/report/input-immutability evidence | Standard plus both full and TP-prefix CtrlRAM routes are Supported with Direct Golden evidence. |
| NT51926 | canonical V2 Standard Merge route | no evidence | DP Replace; CtrlRAM `[1.0.0,2.0.0)` and `[2.0.0,infinity)` profiles each expose single and generic cascade | The 1.x-sourced plan uses header target `0x32F50`/VN `0x1660`; the 2.x-sourced plan uses `0x32A70`/VN `0x149E`. Common FW selects only this real profile boundary; PID, hash, and fixture count do not. TP/full-Flash bases preserve the Flash tail, and version edit validates the final canonical Backup. | trusted profiles plus 1.4.1/2.0.0 direct regression evidence; the 2.0.0 no-edit V1/V2 results match while owner expected differs only at four approved CRC words | Standard and all eight full/TP CtrlRAM interval/plan routes are Supported with Direct Golden evidence. |
| NT51927 | canonical V2 Standard Merge route | no evidence | DP Replace plus one `[1.0.0,infinity)` CtrlRAM profile with single, exact 2-chip, and exact 3-chip plans | Single/2-chip/3-chip regression cases lock the owner-provided 7/10/13-command shapes. Their exact Common FW, PID, hash, and filenames are evidence only. | owner single expected plus owner multi-chip bases/repository-derived replay inputs; profile/map, argv/read-write/report/input-immutability evidence is locked | Standard and all six full/TP CtrlRAM routes are Supported; single full/TP is Direct Golden and 2/3-chip routes remain Contract Only. |
| NT51928 | One Standard Merge capability; no LDC resolves the shared `0x40000` candidate, while selected structurally valid LDC resolves `0x80000` without invalid-input fallback | no evidence | DP Replace accepts exact `0x40000` or `0x80000` Reference and applies one Initial Code/LDC `1..2` selection group; separately declared CtrlRAM profiles expose non-NB single/2-chip/3-chip plans | CtrlRAM profiles explicitly reference their matching TP layout/postbuild facts inside the NT51928 container; this route/processor authority is not inherited by the Initial Code/TP shared-fact relationship. NT51928 NB remains excluded. | direct `gen_flash_bin_v2` NT51928 base + owner typed shared-fact confirmation + manifest-pinned current family/profiles + dual-capacity changed-input evidence | Standard and all six non-NB full/TP CtrlRAM routes are Supported with honest Contract Only evidence; NB remains excluded. |
| NT51929 | canonical V2 Standard Merge route | fixed `0x80000` route with direct owner Golden parity | DP Replace plus one `[1.0.0,infinity)` CtrlRAM profile with single and bounded `2–8` cascade plans | AB has no processor and relocates only the three declared TPB scalars; CtrlRAM single locks registered Combiner 1.13 two-command parity. Cascade compiles `N-1` records from `0x2D100`, writes each `0x0B90` DLM prefix, preserves each `0x0870` NF tail and every inactive record, and authorizes DLM CRC `[0x7128,0x7144)`. Postbuild-owned FWConfig Backup placement is checked against the count-derived aligned expectation. | direct owner AB golden + trusted V2 AB/single/cascade profiles; classified legacy header/CRC differences and final release review remain explicit gates | Standard, AB, and both CtrlRAM routes are Supported; Standard/AB/single CtrlRAM are Direct Golden and cascade remains Contract Only. |
| NT51932 | canonical V2 Standard Merge route | fixed `0x80000` route through the owner-approved NT51929 fact scope | DP Replace plus one `[1.0.0,infinity)` CtrlRAM profile with single and bounded `2–8` cascade plans | AB uses the same exact six-operation no-processor plan; CtrlRAM single uses NF/Normal/VN. Cascade compiles `N-1` records from `0x2D100`, writes each `0x0B90` DLM prefix, preserves each `0x0870` NF tail and every inactive record, and authorizes DLM CRC `[0x7128,0x7144)`. Postbuild-owned FWConfig Backup placement is checked against the count-derived aligned expectation. | direct cascade regression + owner-approved NT51929 AB family facts; independent final firmware/release review remains | Standard, AB, and both CtrlRAM routes are Supported; Standard/cascade CtrlRAM are Direct Golden, AB is Approved Alias, and single CtrlRAM is Contract Only. |
| NT51950 | canonical V2 DP Perspective Standard Merge route, exact-capacity selected | supported AB V2: explicit `1 IC` (`0x80000`) or `Cascade` (`0x100000`) profile map; the operator choice is validated against both TP FWConfig chip counts | DP and CtrlRAM priority: DP Replace has LDC already packaged in DP; `[1.0.0,infinity)` CtrlRAM single and exact 2-IC cascade plans | AB preserves the complete DP AB input, leaves TPA CRC unchanged, relocates TPB DIFF, and permits the staged Combiner to change only TPB ILM/DLM/CRC bytes. CtrlRAM Cascade writes only the active `0x0910` DLM prefix, preserves its `0x0AF0` NF tail, and uses fixed Backup `0x36000`. | direct CtrlRAM single golden plus owner-approved NT51951 fact-scoped Cascade geometry/postbuild alias; the NT51951 output identity/capacity is excluded. AB `1 IC` stays Contract Only although the NT51950 BOE case exists, and AB `Cascade` golden remains missing. | All Standard, AB, and CtrlRAM routes are Supported; weaker capacity/mode evidence remains Synthetic, Approved Alias, or Contract Only as declared. |
| NT51951 | canonical V2 DP Perspective Standard Merge route, exact-capacity selected | supported selector-free AB V2 map (`0x100000`); no IC-number field is presented | DP and CtrlRAM priority: DP Replace has LDC already packaged in DP; `[1.0.0,infinity)` CtrlRAM single and exact 2-IC cascade plans | AB preserves the complete DP AB input, leaves TPA CRC unchanged, relocates TPB DIFF, and permits the staged Combiner to change only TPB ILM/DLM/CRC bytes. CtrlRAM Cascade uses the same masked record and fixed Backup contract in the distinct `0x80000` container. | direct CtrlRAM single plus direct AUTO_PRJ-599 exact-2-IC Cascade golden; registered Combiner drift is confined to four approved CRC words. AB is Contract Only. | All Standard, AB, and CtrlRAM routes are Supported; alternate Standard capacities remain Synthetic Oracle, AB is Contract Only, both CtrlRAM full-Flash routes are Direct Golden, and both TP-only routes remain Contract Only pending independent TP expected outputs. |

## Workflow promotion gate per IC/mode

- authoritative memory map, region atomicity, and owner;
- blank/reference initializer and canonical profile;
- explicit integrity disposition for every processor stage;
- valid/invalid fixtures and expected output SHA-256;
- mutation/processor diff review;
- UI catalog visibility and terminology decision;
- release/support owner sign-off.

## Replace-specific evidence still required

- DP Replace: all ten selectable ICs have executable canonical maps and whole-part atomicity. Same-build FlashCode/Initial Code controls prove full-output equality for every admitted route, including separate NT51928 DP/LDC writes; catalog Evidence-open states still require firmware-owner release review and any independently requested direct output package. NT51928 NB is not admitted;
- CtrlRAM Replace: complete named CtrlRAM regions/groups and post-processing dependencies;
- IC num: UI and request model must bind Replace to the selected IC before presenting region choices; two-option ICs use text choices such as `single`/`cascade`, while three-or-more concrete count ICs use numeric count selection with future room for Other/custom exceptions;
- CRC/header: exact legacy `combiner.exe` version, invocation, read/write ranges, execution order, and golden evidence;
- General: globally forbidden/protected ranges, alignment, overlap, and post-processing trigger rules.
