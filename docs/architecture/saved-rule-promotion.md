# Saved General Rule Promotion

General Merge and General Replace are core authoring features. They are not disposable manual modes.

This design describes how a reviewed general mapping could become a reusable
rule. The [current implementation](#current-implementation-status) supports
document inspection only.

## Terms

| Term | Meaning |
| --- | --- |
| General mapping | User-authored set of source-to-target mappings created in General Merge or General Replace. |
| Saved rule | Versioned profile fragment generated from a validated general mapping. |
| Promotion | Review process that makes a saved rule selectable from normal profile/catalog workflows. |
| Compatibility envelope | Exact bundle/profile/family/map binding plus a parent-narrowing access envelope. |

## Core principle

A saved rule is data, not code.

It must never contain shell commands, executable paths, script bodies, processor definitions, output
naming overrides, or hidden byte mutation logic. Each mapping compiles through the parent profile to:

```text
copy-range
replace-range
```

## Saved rule fields

V2 model:

```text
SavedCompositionRule
  ruleId
  ruleVersion
  displayName
  description
  compositionKind: merge | replace
  sourceExperienceId: general-merge | general-replace
  parentBinding
    exact bundle/profile/family ids, versions, hashes
    canonical mapId
  outputInitialization?                 # General Merge only
    capacity
    fillByte
  promotion
  slotTemplates[]
  mappingFragments[]
  accessEnvelope
    maximumMappingCount
    maximumTotalWriteBytes
    per-slot input-length narrowing
  validationRuleIds[]
  processorStageIds[]
  owner
  reviewers[]
  evidenceRefs[]
```

For General Merge, the saved rule closes over the exact logical-output
capacity and blank fill byte together with its mappings. A consumer cannot
silently override either value. Changing capacity or fill produces a new rule
revision because it changes bounds, the compilation fingerprint, Preview
identity, and potentially output bytes. A future parameterized rule must
declare a reviewed typed parameter and bounds; an unrelated UI/CLI value is
not an implicit parameter.

General Replace has no saved blank initializer. It continues to clone the
required immutable Reference, and the exact parent/map compatibility plus the
accepted Reference resolves output capacity.

The accepted future General Replace execution boundary is parent-authority
only. A rule may execute only after its exact Trusted Parent resolves and the
parent already owns every authorable region, protected-range decision,
required POSTBUILD stage, processor/tool binding, parameter, and allowed-write
range. The rule and its access envelope may narrow those facts but cannot add,
replace, omit, or broaden them. The compiled parent decides whether the
resolved mapping targets require POSTBUILD; the rule cannot turn that stage on
or off. Processor-free mappings execute only when the parent admits that exact
shape, while TP-touching mappings remain blocked until the parent stage,
golden evidence, and applicable firmware-owner gate are satisfied.

The rule stores only the exact parent binding identity; it never embeds or
duplicates the Trusted Profile/Family/Bundle documents. Importing a rule does
not import trust. The exact parent bundle must be installed and verified
through the Trusted Catalog independently, or the rule remains incompatible
and review-required.

## Local authoring and published identity

A local saved-rule file is an editable authoring document. After loading it,
the user may change its contents and save back to the same file path. This is
Save-in-place, not creation of an unrelated rule. The path is storage metadata,
not rule identity, and the rule may retain the same `ruleId` and display name.

Published identity is immutable. It is the reviewed rule id, semantic version,
and canonical content hash together with the exact parent binding. When any
semantic content changes:

1. the canonical content hash changes;
2. the local working copy returns to `Draft`;
3. prior approval, review, evidence attachment, promotion, and trusted status
   do not carry forward;
4. the modified draft cannot impersonate an installed rule with the same id
   and version; and
5. republishing requires a new `ruleVersion` and the applicable promotion
   gates.

Save-in-place may therefore overwrite the editable local JSON file, but it
never mutates an already installed Trusted Catalog snapshot. Installed
versions remain immutable and addressable by their original id, version,
content hash, and parent binding. Historical reports keep those same values,
so later edits to the authoring path cannot change the meaning of an earlier
build.

A rule opened from an installed Trusted Catalog entry is read-only. Choosing
Edit creates an editable working copy outside Catalog-managed storage; it does
not grant Save-in-place authority over the installed file. The copy may retain
the logical `ruleId` and display name, but its first semantic change makes it a
Draft and republication requires a new version. Presentation distinguishes
**Trusted — read only** from **Draft working copy**. Save-in-place applies only
to an ordinary user-owned/imported authoring path.

## Resource-limit authority

General authoring uses the intersection of Application technical ceilings
and Trusted Parent limits for mapping count, total write bytes and input-file
lengths. Each source range must fit the accepted input. An unreferenced file
tail is allowed within the whole-file and slot limits.

Saved Rule inspection separately checks the document's `accessEnvelope`
against its mappings and the current parent. It never supplies limits to
General Merge Preview or Build.

The currently pinned v2 Saved Rule schema carries mapping-count and total-write
caps but no per-slot input-length narrowing. Adding that narrowing requires a
versioned schema revision and strict loader/compiler round-trip tests; a
consumer must not invent it from UI state.

## Mapping fragment fields

```text
MappingFragment
  fragmentId
  operationKind: copy-range | replace-range
  parent-slot or rule-slot
  sourceRange
  targetRegionId
  targetOffset
  overlapPolicy
  reason
```

## Promotion gates

A general mapping can become a saved rule only after:

1. The profile compiler validates every range and operation.
2. It does not cross forbidden/protected regions.
3. It satisfies persona access policy for the target normal workflow.
4. It has no undeclared overlap.
5. It declares processor/tool dependencies if it changes any integrity/header range.
6. It has deterministic operation order.
7. It passes synthetic tests.
8. It has golden evidence when firmware semantics are affected.
9. It is reviewed by the relevant owner for `R2`/`R3` risk.
10. A General Merge rule declares one exact output capacity and blank fill
    byte; a General Replace rule declares neither.
11. Every resolved mapping count, total-write size, and input length is within
    the intersection of Application, Trusted Parent, and rule limits.

## Catalog behavior

A promoted saved rule may appear as:

- a named option inside Standard Merge;
- a named option inside AB Merge;
- a named option inside DP Replace / CtrlRAM Replace;
- an advanced preset inside General Merge / General Replace.

The rule is available only when its compatibility envelope matches the current IC/profile/mode.

## Current implementation status

The CLI supports two read-only operations on
[Saved Rule v2](../contracts/saved-composition-rule-v2.md) documents.

- `saved-rule validate <rule.json>` checks the complete schema, exact current
  parent, promotion, slot policy, validation and processor references, initializer
  and access envelope. The result includes the canonical content hash, parent,
  mapping count and untrusted Draft state.
- `saved-rule mappings <rule.json>` performs the same checks and prints the
  normalized rows and CLI mapping fragments. It reads no firmware bytes.

Both commands reject v1 with `saved-rule.schema-version.unsupported`.
They also reject the 1.2.1 NT51926 General Replace parent with
`saved-rule.v2.parent-narrowing-invalid`. The parent must match the current
bundle, profile, family and map exactly.

For General Merge Preview or Build, provide `--size`, optional `--fill` and
one or more `--mapping` arguments. Replace each source placeholder in the
printed fragments with the corresponding file path. Neither command loads
a rule or inherits its initializer. Publication, promotion into normal
workflows and UI Saved Rule authoring remain outside this CLI contract.

## Versioning

Saved rules use semantic versions. Any change to General Merge output
capacity, blank fill byte, target ranges, processor dependencies, overlap
policy, or output bytes is at least a minor version bump and may require
golden re-approval. Breaking compatibility with existing profile contexts
requires a major version bump or a new rule id.

## Audit

Reports must show whether an operation came from:

- built-in profile;
- runtime general mapping;
- saved rule;
- external processor.

Saved-rule provenance includes the exact rule id, version, and canonical
content hash used by the build, not the mutable local file path.

This prevents a promoted rule from becoming invisible magic.
