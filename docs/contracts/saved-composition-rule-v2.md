# Saved Composition Rule Contract 2.0

Retired in 1.3.0. NFC refuses a 2.0 file with `saved-rule.v2.unsupported`. The text below is
historical contract evidence. It has no production parser. Use
[Saved Rule 3.0](saved-composition-rule-v3.md).

The executable schema is
[`saved-composition-rule-v2.schema.json`](saved-composition-rule-v2.schema.json). A saved rule is a
reviewed, constrained overlay on one trusted Customized Merge profile. It is not an
alternate executor or script format.

## Runtime version policy

Production validation and mapping inspection support
[Saved Rule 3.0](saved-composition-rule-v3.md). Saved Composition Rule JSON v1 remains historical contract evidence, but
has no production parser, projection, import, migration, or emission path.
`saved-rule validate` and `saved-rule mappings` reject a v1 document with
`saved-rule.schema-version.unsupported` and direct the operator to migrate the
document to v2 before inspection. Migration is an external,
owner-reviewed document change; the runtime never guesses a v2 Parent binding
or access envelope from v1 content.

The separate IC YAML Saved Rule format was retired on 2026-12-12. Both
commands reject its `schema-version` declaration with
`saved-rule.schema-version.unsupported` and require 2.0 or 3.0 JSON. No YAML import,
identity conversion or migration is provided.

In 1.3.0, these commands inspect documents only. `run` refuses 2.0 files.
To build, save the rule again as 3.0 or supply manual `--mapping` values
with `--size` and optional `--fill` to `customized-merge build`.

## Exact parent binding

Every rule binds the exact parent bundle, profile, and firmware-family ids, versions, and SHA-256
values plus the canonical map id. A changed parent invalidates the rule until it is reviewed and
republished. A separate `mapContentHash` is forbidden
because a map is not an independently hashed artifact. The rule cannot broaden parent region
access, map write constraints, input policy, processor authority, or output naming.

`parentBinding` is an exact identity/reference, not an embedded copy of the
trusted profile, family, map, or bundle. Moving or importing a rule alone never
imports trust. The separately installed Trusted Catalog must resolve every
declared identity to the current parent. A missing or changed parent is
incompatible. Neither command rewrites the document or its canonical hash.

The 2026-12-12 owner decision retires the only earlier registration,
the NT51926 General Replace parent published in 1.2.1
([ADR 0091](../adr/0091-saved-rule-earlier-published-parents.md)).
General Replace itself is retired, so no registration declares an earlier parent.

New rules use `compositionKind = merge` and `sourceExperienceId = customized-merge`.
For inspection only, the reader recognizes `general-merge` in existing v2 files.
It projects the former logical profile ID and the exact pre-rename IC tree hashes
from `f39e8474b` to the item 46 identities before matching the full parent.
The file and its canonical content hash remain unchanged. Other workflow pairs
fail with `saved-rule.v2.contract-invalid`. Other parent changes still require
review and fail with `saved-rule.v2.parent-narrowing-invalid` at `$.parentBinding`.

## Editable file and immutable publication lifecycle

The local JSON path is not part of saved-rule identity. An authoring client may
load a rule, modify it, and save it back to the same path. This overwrites only
the editable working document; it does not mutate an installed Trusted Catalog
entry or a previously published snapshot.

Canonical published identity consists of `ruleId`, `ruleVersion`, the
canonical rule content hash, and the exact `parentBinding`. Any semantic edit
changes the content hash and returns the working document to `Draft`. Previous
approval, review, evidence, promotion, and trusted status are invalid for the
edited bytes. The draft may retain its logical `ruleId` and display name, but
it must not resolve as the installed version with the old hash, and it must
receive a new `ruleVersion` before republication.

Installed versions are immutable. Build/report provenance records the exact
rule id, version, content hash, and parent binding that were resolved at
compile time. Reloading or overwriting the original authoring path cannot
retroactively change an earlier report or trusted version.

The canonical content hash is SHA-256 over the schema-valid semantic JSON
projection. Object properties are written in ordinal name order, array order
is preserved, and JSON scalar values are emitted in normalized form. The
root `displayName` is excluded; host path, whitespace, indentation, and source
property order are not inputs. Every other declared field is included.

Catalog-managed rule paths are read-only. An editor that opens an installed
Trusted Catalog entry must create a separate editable working copy before
accepting changes. That copy may retain the logical `ruleId` and display name,
but it becomes a Draft when its semantic bytes change and requires a new
`ruleVersion` before republication. Save-in-place authority applies only to an
ordinary user-owned/imported authoring path, never to Catalog storage.

Customized Merge additionally closes over one `imageInitialization` object. It declares
`kind = blank`, one exact positive `capacity` in the supported in-memory range, and an optional
`fillByte` in `0..255`; omitted fill is exactly `255` (`0xFF`).
Normal rule consumption uses the closed-over value and cannot accept an out-of-band capacity or
fill override. Changing capacity or fill changes the rule and compiled output identity.

`slotTemplates` may add declarative BIN slots. `mappingFragments` compile to the parent's normal
`copy-range` operation. Source ranges are relative to a named parent/rule slot;
targets are offsets within canonical map regions, never absolute unowned writes. Equal length,
bounds, alignment, overlap, atomicity, protected range, and processor dependencies are checked by
the same profile compiler.

Parent input slot ids and rule `slotTemplateId` values are one disjoint namespace. A rule whose
slot template collides with any exact Parent slot is compatibility-invalid and must fail closed;
it cannot shadow or rebind the Parent's required input.

The Customized Merge authoring contract currently admits only
`overlapPolicy = reject`. Any intersection between two user-authored target
ranges is an order-independent blocker even though the wider profile operation
vocabulary contains reviewed overlap policies for other built-in workflows.
The pinned v2 schema's broader enum is not permission for a General Saved Rule
to use `allow-declared` or `replace-existing`; such a rule is not executable or
promotion-eligible.

`accessEnvelope` can only narrow the parent profile. It caps mapping count and total write bytes and
limits target region ids. `validationRuleIds` and `processorStageIds` reference definitions already
owned by the parent profile; a saved rule cannot introduce processor parameters, commands, paths,
scripts, or new mutation primitives.

## Resource-limit resolution

General authoring intersects Application technical ceilings with the exact
Trusted Parent's semantic and per-slot length limits. During Saved Rule
inspection, the v2 admission checks the declared regions, mapping count and
total write bytes against the document's `accessEnvelope`. Inspection does
not supply a resource policy to the planner.

Bytes outside a mapping's declared source range are not rejected solely
because they form an unreferenced file tail. The complete file must still fit
the Application technical ceiling and resolved slot length contract, while
every mapped range must independently fit the accepted immutable input.

The pinned v2 schema currently represents `maximumMappingCount` and
`maximumTotalWriteBytes`, but does not carry per-slot input-length narrowing.
That capability requires a versioned schema revision plus strict
loader/compiler round-trip and negative tests; it is not inferred from local
UI or CLI state.

## Promotion

Promotion uses the same monotonic stages as composition profiles. Migration or successful parsing
does not promote a rule. `supported` requires an empty blocker list, exact parent compatibility,
owner/reviewer approval, and required golden evidence. Original input names remain trace metadata;
the parent profile remains the sole output naming policy.

## Customized Merge output initialization

A reproducible Customized Merge saved rule owns one exact logical-output capacity,
one blank fill byte, and its mapping fragments as one reviewed unit. The fill
defaults to `0xFF` only when the versioned rule declaration omits it under a
schema rule that explicitly defines that default; an explicit value may be any
byte in `0x00..0xFF`. Rule consumers cannot supply a hidden capacity or fill
override. Either change creates a new rule revision and changes its canonical identity.

The pinned v2 JSON schema carries this initializer as
`imageInitialization`. Inspection defaults an omitted `fillByte` to `0xFF`.
Manual Customized Merge commands supply their own initializer independently.
