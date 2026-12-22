# ADR 0076: Layout-declared NVT end flag

Status: Proposed (NVT-END-FLAG-1113-01 with its release pin companion
NVT-END-FLAG-RELEASE-PIN-1113-01; owner decisions 30, 35 and 37 of
2026-09-26; independent design review ACCEPT-WITH-CHANGES of revision 2 and
ACCEPT of revision 3 with the findings incorporated; firmware-owner and
release-owner attestations required).

Amends: [ADR 0015](0015-canonical-firmware-map-and-compiled-composition.md),
section "Canonical firmware resolution", and
[ADR 0016](0016-typed-firmware-metadata-values.md), only for which NVT marker
locates the canonical FWConfig Backup of a layout that declares its end flag.
Retains [ADR 0012](0012-cmi-dp-and-nvt-fwconfig-metadata.md) (Backup at the
end flag terminal `T - 0xFFF`) and the Dynamic DiffDLM postcondition of
[ADR 0031](0031-ctrlram-profile-intervals-and-build-plan-authority.md).

## Context

ADR 0015 fixed the canonical FWConfig source as the unique NVT Backup: one
complete `00 4E 56 54` marker, `unique` selection, result offset `-0xFFC`.
Profiles bound the search to a template range, but the compatibility reader
counted markers over the whole image. Display OSD content of NT51950/NT51951
can hold a complete marker, so a 512 KiB Standard Base became an invalid AB
Base and a captured envelope failed its FWConfig Backup validation
(`BUG-20260926-osd-tail-nvt-marker-blocks-base`). All 198 committed Golden
BINs carry markers only at the end flag right after each bank's FWConfig
Backup. For NT51919/NT51929/NT51932 that position is IC-Count-derived; the
other ICs' declared TP sections end at their end flag.

## Decision

1. A layout declares its NVT end flag when every canonical FWConfig Backup
   NVT locator its map selects has a search range exactly as long as the
   marker, at one position, with `unique` selection and offset `-0xFFC`. A
   map declares it for all such locators or for none (family build rejects
   a partial or split declaration).
2. Where a layout declares its end flag, only the marker there locates the
   Backup; a complete marker anywhere else is neither counted nor rejected.
   This applies to every use of the marker: CtrlRAM Base classification (each
   AB bank at its bank-local end flag), FWConfig Backup validations, CtrlRAM
   admission and inspection, and TP-input reads in Standard, General and AB
   Merge. DP Replace is retired; its declared locator follows the same rule.
3. NT51950 and NT51951 declare the end flag `flash [0x36FFC,0x37000)` in their
   Standard/DP Replace/General, CtrlRAM Replace and AB layouts (for AB, each TP
   input and bank-locally each bank). The Backup start stays `0x36000`.
4. Resolving a declaration either succeeds or fails. It succeeds without a
   declaration only for a family in the named migration inventory
   (`FirmwareNvtEndFlagMigration`), whose readers keep their existing template
   locators and existing compatibility read, unchanged and not newly
   authorized. A missing, inconsistent or unavailable declaration fails and
   the Backup is unreadable; it never falls back to a whole-image search.
5. The inventory lists the pending runtime families (the NT51917/923/926/
   927/928 fixed-layout families of the later small R3 item, and the
   NT51919/929/932 families, including their AB family, of the later
   count-derived item). It may only shrink through admitted changes; tests
   pin it and the named reader inventory. When it is empty, the compatibility
   state and the no-declaration reader overloads are deleted in the same batch.
6. The trusted profile-selective resolution resolves only a profile's required
   structures, so AB map resolution is unchanged. The generic public
   `ResolveMap(inputs)` resolves every selected structure: with TP A/B inputs it
   now also requires each input's end-flag marker, and without them it stays
   pending as before; no production code calls it.

## Rejected options

- Counting markers inside the declared TP section: an OSD-half marker at a
  B-bank TP-section offset would still be AB evidence.
- Deriving the end flag as "TP section end minus 4" in code: not declared for
  NT51919/929/932, whose declared TP section ends at `0x40000`.
- Falling back to a whole-image search when a declaration cannot be resolved:
  fails open; only the named migration inventory keeps the old read.
- A new explicit end-flag field or `end-flag` selection kind (deferred, not
  rejected): self-describing and extensible to count-derived positions, but it
  needs a firmware-family schema version, normalizer, Domain selection kind
  and trust-index materialization changes. Revisit with the count-derived
  NT51919/929/932 item.

## Consequences

- No output byte, write range, order, CRC/header, padding, truncation or
  naming changes. Four family documents change, so family, profile, bundle,
  trust-index, capability-policy and Golden-manifest pins are re-issued; the
  release package scripts re-pin the policy and trust-index digests under the
  separate release record, which needs a release-owner attestation besides the
  firmware-owner attestation of the main record.
- Saved General Merge rules bound to the previous NT51950/NT51951 family
  identity no longer admit (owner decision 37; General Merge is hidden and
  will be re-implemented).
- NT51950/NT51951 inputs are accepted with extra markers away from the end
  flag and rejected when the end flag lacks the marker even if one exists
  elsewhere.
- A marker exactly at a bank's end flag is evidence by rule: an OSD-half
  marker at `0x76FFC` of a 512 KiB NT51950 Standard Base makes it AB with an
  invalid B bank (accepted boundary).

## Verification

The two former fail-closed regressions pass; negative cases reject a missing
end-flag marker for the same reason as a missing marker; boundary tests pin
`0x76FFC`; declaration, inventory and reader-inventory tests pin the scope;
every applicable certified NT51950/NT51951 Golden output case executes with
unchanged expected bytes (the marker scan is auxiliary); firmware-owner and
release-owner attestations are recorded at the exact final-evidence head.

## Proposed amendment: declared-first TP-bank fallback (2026-12-05)

Status: **Proposed**. This section records the owner's 2026-12-05 direction
and the fbk1 implementation boundary; it does not rewrite the historical
decisions or authorize any moved write position.

Replace decisions 2 and 4 with the following read policy:

1. Domain owns one NVT end-flag location process for a Standard Base, a TP
   input and each AB bank, using that artifact's own coordinates. Every
   canonical Backup reader, including marker-relative metadata resolution,
   uses this owner. The existing bounded compatibility scan is shared, not
   copied into a second search implementation.
2. Try the exact declared four-byte position first. An exact hit preserves
   the previous bytes and diagnostics, including AB marker evidence when
   its Backup has a version/bar or IC-count issue. Such issues remain
   reported without deciding the recognized AB kind.
3. If that position does not hold the complete marker, require an explicit
   layout-owned TP read area or canonical TP code range. Search only that half-open range in the
   named address space, never the complete image or a filename-derived
   extent. Require exactly one complete marker. Zero or several matches
   retain the existing unreadable/ambiguous refusal. A unique fallback
   match counts as bank evidence only when its Backup is inside that TP
   area, its version and complement agree, and its IC count is positive.
   Otherwise report the same result as no marker. In particular, arbitrary
   Display OSD content must not promote a Standard image to AB.
4. Publish one nonblocking read notice identifying the artifact/bank and
   found position. Preserve fallback provenance in metadata outcomes;
   declaration hits emit no fallback notice. A discovered position never
   changes a declared position, operation, processor write range, version
   write plan or output byte.
5. A Backup-derived write using fallback evidence is refused with
   `firmware-config.end-flag-fallback-write-unavailable`. This includes
   version-plan creation, CtrlRAM postbuild/version admission, shared
   runtime version lowering, bank-reference native-count admission and
   final-output Backup version/placement obligations. Supporting a moved
   write requires separate owner-authorized layout, processor, version
   propagation and complete-byte/write-range evidence.
6. If a sparse CtrlRAM layout lacks a complete declared TP code area, do
   not reinterpret its system-owned root as TP. Keep its existing typed
   unreadable refusal when the declared marker is absent. Completing
   fallback for that layout requires the missing artifact-local TP area
   declaration or an explicitly authorized binding to an existing one.

The four inventory families retain their existing no-declaration behavior
in this change. A separate migration may use this process without a fixed
position only after it binds an explicit TP range and audits changed
outcomes. The canonical input-only NT51929 metadata observation is a known
changed outcome: complete-image markers at `0x2EFFC` and `0x6EFFC` currently
make the compatibility read ambiguous; `flash [0x7000,0x40000)` contains only
`0x2EFFC`, whose Backup at `0x2E000` has a valid complement and IC count 1.
This is input evidence, not complete-output certification or support
promotion. The inventory and compatibility overloads remain until every
required route has an authorized replacement and deletion evidence.

### fbk1 reader and write boundary inventory

The semantic owner is `FirmwareNvtEndFlag` (Domain), disposition
`extend-owner`. `FirmwareConfigMetadataReader` reuses its location result
and retains the existing compatibility metadata decoder. Canonical
`FirmwareFamilyResolutionDefinition` marker-relative resolution reuses the
same exact-marker scan. There is one scan implementation; the former
Application scan and Domain-local scan no longer coexist. The Architecture
test `NvtEndFlagSearchHasOneImplementation` guards the removed definitions.

| Reader / consumer | Path through the owner |
| --- | --- |
| Standard Base classification and event-buffer metadata | `FirmwareArtifactClassificationResolver.CtrlRam` resolves Standard consensus, then the Backup reader and canonical metadata projector. |
| AB Base identity and bank inspection | The same classifier slices each declared bank before calling the Backup reader. Only fallback evidence requires a valid Backup before contributing one bank marker. Trusted structure recognition remains independent. |
| TP input admission and AB pair topology | `CompiledInputArtifactInspectionService`, `FirmwareConfigChipCountDiagnostics` and `AbMergeTopologyAdmission` consume the same accepted prefix and declaration. |
| TP/reference informational versions | `CompiledInputArtifactObservationService.DecodeTp` uses the Backup reader. |
| Legacy display and postbuild selection | `BuiltInFirmwareInspection` and its metadata partial call the Backup reader through `ReadCtrlRamBaseNvtEndFlag`. Missing touch declarations retain unreadable results. |
| Canonical metadata and full-image inspection | `FirmwareMetadataInspector` calls the family/physical metadata resolver; `FirmwareConfigGeneralParametersProjector` uses that exact result. Snapshot notices deduplicate repeated bindings of one artifact/marker. |
| Metadata read extent | `FirmwareFamilyResolutionDefinition.MetadataReadEnvelope` includes the declared touch range without shortening any existing read requirement. |
| IC partial bank reference count | `IcRuleCompiler.BankReplace.Reference` calls the shared locator with the selected bank's declared TP code region rebased into bank-local coordinates. |
| Retained V2 partial bank reference count | `TrustedProfileBundleCatalog.ReadPartialBankNativeCount` resolves canonical metadata through the family owner. |
| Final output and selected bank output | `CompositionRunService.FinalOutputValidations` and its bank-reference adapter call the Backup reader in the appropriate local coordinates. |

| Backup-derived write path | Refusal and requirements for an authorized extension |
| --- | --- |
| `FirmwareConfigVersionWritePlan.CreateFromCanonicalBackup` and Infrastructure version-plan admission | Refuse fallback before constructing/rebasing a plan. A moved write needs a declared source block, destination and proven version propagation. |
| CtrlRAM postbuild context | Refuse fallback before execution admission. A moved Backup needs an explicit TP-area binding plus reviewed processor source/destination and write authority. |
| Shared IC/V2 runtime version lowering | Return the typed fallback refusal with no patches or postbuild write ranges. `RuntimeReferenceCompilationProof` cannot use a fallback envelope as patch authority. An extension needs the same declared source/version/processor contract in both compilers. |
| IC and V2 partial-bank reference admission | Refuse a fallback before admitting native-count-dependent bank processing. An extension needs exact native-count provenance, reviewed relocation/write declarations and postbuild parity; TP read authority alone is insufficient. |
| Final version, placement-authority and expected-address validators, including selected banks | Refuse fallback; never move either output or immutable-reference mutation exemptions. An extension needs declared ranges, inactive-byte preservation and complete output evidence for every affected bank. |

All fallback write refusals use
`firmware-config.end-flag-fallback-write-unavailable`; native IC admission
retains its typed `UnsupportedPlan` envelope with that exact subject.
Declared hits preserve their former issue codes and checks. No profile,
processor or version-write declaration changes in fbk1.

### Owner answers and read-area declarations (2026-12-05, 12:02 +08:00)

The project owner answered "照建議" to both recommendations: the three
artifact-local ranges below apply to all 29 CtrlRAM maps, and bank B must
search independently when its declared marker is absent even when bank A
hits its declared marker. This amendment remains **Proposed** until the
owner approves the pull request; these answers grant no moved write authority.

| Map family | Maps | TP read authority in artifact-local flash coordinates |
| --- | ---: | --- |
| NT51923 / NT51926 | 4 / 5 | `[0x00000,0x3C000)` |
| NT51927 / NT51928 | 6 / 6 | `[0x00000,0x35000)` |
| NT51950 / NT51951 | 4 / 4 | `[0x0A000,0x37000)` |

The existing IC metadata-family envelope owns each map's additive
`tpReadArea` declaration (address space, start and length). The normalizer
projects it to `FirmwareImageMap`; `FirmwareNvtEndFlag` consumes it before
the existing canonical TP-code region projection. It is not a physical
region, region access rule, processor range, version plan, or relocation
instruction. Existing trusted bundle JSON schemas and JSON declarations
remain frozen; this additive field is admitted only by the IC envelope's
strict DTO reader, not by those bundle schemas. Geometry comparisons cover
all 29 maps against the retained declarations.

Native partial-bank admission reuses its existing `tp-code-region` bank
references, rebases each declared region by that bank's start, and passes
the resulting read authority to the same Domain owner. It no longer loses
the authority by constructing an end-flag declaration without a map or
bank read area. A moved valid Backup now reaches the exact typed write
refusal instead of a native-count mismatch.

TP inspection reuses the metadata returned by the positive-count assessment;
notice publication does not locate a second time. Complete metadata notices
flow through the common formatter, BIN inspection snapshot and authoring
inspection issue list. Warning notices remain nonblocking, and cannot hide
a different slot's blocking admission issue. Repeated bindings of the same
artifact and marker still publish one notice.

The fixed-layout declarations introduced by `4bf655b6` intentionally differ
from the retained JSON's broad marker locators. Comparison tests retain all
54 exact locator deltas rather than changing the JSON or claiming complete
declaration parity. Consumer comparisons amend only these known read
declarations using independently fixed positions, while retaining the JSON
field decoders and complete value assertions. Migration tests now distinguish
the fixed declared families from the four remaining compatibility families.

### Read-only assessment of the four remaining inventory families

The existing Standard and AB declarations for NT51919/NT51929/NT51932
provide bank-local `flash [0x7000,0x40000)` TP code areas. The two CtrlRAM
inventory families do **not** bind a complete TP code area in their sparse
maps. Thus a no-fixed-position version of the same location process is
feasible for the declared Standard/AB areas, but deleting the whole-image
compatibility path and inventory is not yet justified for every route.
No migration code, declaration or expected byte was changed for this
assessment.

The following rows cover all 12 matching cases in the canonical manifest.
Every listed marker is unique within the declared TP area and its Backup
passes the version/bar and positive-count checks. For AB, A and B are
checked independently. Marker-free DP inputs remain unreadable. Hashes of
all 42 firmware artifact/bank rows were checked against their manifests;
the complete rows, dispositions and aliases are in the local test-area
evidence file `fbk1-migration-cases.json`.

| Canonical case | Marker start in local flash coordinates | Native count / result difference |
| --- | --- | --- |
| `nt51919-standard-merge-gen-flash-alias` | TP and expected `0x2EFFC` | 1; none; fact-scoped alias only. |
| `nt51929-gen-flash` | TP and expected `0x2EFFC` | 1; none. |
| `nt51932-gen-flash` | TP and expected `0x33FFC` | 5; none. |
| `nt51919-ab-t05-d06-alias` | TP A/B and expected banks A/B `0x2EFFC` | 1 per bank; none; alias only. |
| `nt51929-ab-t05-d06` | TP A/B and expected banks A/B `0x2EFFC` | 1 per bank; none. |
| `nt51932-ab-t05-d06-alias` | TP A/B and expected banks A/B `0x2EFFC` | 1 per bank; none; alias only. |
| `nt51932-fw200-cascade3-auto-prj-525-20260718` | TP and expected `0x30FFC` | 3; none; approved difference contract remains. |
| `nt51932-diffdlm-nf-mask-cascade4-20260727` | Reference and expected `0x31FFC` | 4; none; approved difference contract remains. |
| `nt51929-fw200-single-auto-prj-594-20260717` | TP and expected `0x2EFFC` | 1; none; approved difference contract remains. |
| NT51929 CtrlRAM normal-cross, 2026-07-24 (expected SHA-256 prefix `9fd3302e8673`, see evidence rows for exact identity) | Reference and expected `0x2EFFC` | 1; none; approved difference contract remains. |
| `nt51919-fw200-single-nt51929-alias` | TP and expected `0x2EFFC` | 1; none; alias only. |
| `nt51929-certified-metadata-inputs-20260904` | FlashCode observation `0x2EFFC`; Initial Code has none | 1; compatibility readability changes from ambiguous to readable. Input-only evidence; the additional marker is outside TP at `0x6EFFC`. |

These are location/validity observations, not output execution or a
support claim. The existing canonical metadata locator already bounds its
search; the changed observation above concerns the separate compatibility
reader. Removal also needs tests for absent/ambiguous/invalid markers,
bank-local source binding, notices and every Backup-derived write refusal.

The fbk2 reassessment revalidated all 42 artifact/bank hashes and marker
observations across these same 12 cases. There is still exactly one
readability change: the input-only NT51929 FlashCode observation with its
second marker outside TP. The three approved read ranges apply to the six
fixed families only; they do not declare complete TP read authority for
the remaining NT51929/NT51932 CtrlRAM maps. Consequently neither the four
migration-family entries nor the whole-image compatibility reader can be
deleted by this amendment. No migration entry or compatibility entrance
is removed.
