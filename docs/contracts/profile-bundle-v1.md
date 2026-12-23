# Profile Bundle Contract 1.0

Retired: 1.3.0 removed the profile bundle loaders, registries and the prebuilt
catalog. The embedded IC files are the only profile source, bound to the release by
[ADR 0088](../adr/0088-embedded-ic-file-receipt.md). This document describes
packages before 1.3.0.

The executable schema is [`profile-bundle-v1.schema.json`](profile-bundle-v1.schema.json).
A bundle is the closed production allowlist for schemas, firmware families, composition profiles,
evidence manifests, and saved rules.

## Hash and trust model

`contentHash` is SHA-256 over an RFC 8785 JSON Canonicalization Scheme (JCS) UTF-8 encoding with no
BOM. The encoded value is an array of entry objects containing exactly `entryId`, `kind`, `path`,
`schemaId`, and `contentHash`, sorted with ordinal string comparison by those fields in that order.
The bundle manifest itself is excluded so the hash is not recursive. The loader receives the
expected bundle hash from the release/install authority identified by `trustAnchorBindingId`; a
bundle cannot trust its own declared hash.

Every listed entry is hashed before parsing. The full directory JSON loader rejects:

- duplicate JSON keys, ids, or paths;
- unknown or missing properties and noncanonical ids or paths;
- unlisted files, missing entries, orphaned schemas/evidence, and case-colliding paths;
- absolute paths, `..`, path escapes, reparse points, or mutable executable paths; and
- content, schema, or bundle hash mismatch within the closed snapshot or against its supplied
  verified anchor.

Directory-source runtime content is below one loader-selected immutable bundle root. Profile documents cannot
contain host paths, commands, scripts, or arbitrary processor parameters.

Each listed schema declares exactly the Draft 2020-12 `$schema` URI and the `$id` named by its
manifest `schemaId`. Schema and content validation run only over immutable bundle snapshots with
format assertions enabled. `$ref`, `$dynamicRef`, and `$recursiveRef` must be local fragment
references; nested `$id` and `$schema` declarations are rejected. A profile bundle therefore cannot
discover schemas from the network, another bundle, or mutable process-global state.

The loader validates the manifest against its compiled immutable bootstrap schema before it reads
manifest-declared entries. The caller supplies the expected `contentHash` and
`trustAnchorBindingId` from release/install authority; a bundle cannot select or replace either
value. After closed inventory capture and entry validation, the loader rereads the manifest and
rejects a changed raw manifest hash.

The release/install adapter verifies its release manifest and package signature before it constructs
the anchor supplied to this loader. Those authority-verification mechanisms are not replaceable by
the bundle's self-declared fields.

The compiled bootstrap schema is not an entry in the bundle it validates. Every schema that is
listed by a bundle must instead be referenced by at least one non-schema entry; unused schemas are
rejected as orphans.

## Build-bound built-in admission

Packages before 1.3.0 could load built-in bundles from a build-bound pack,
`profiles/built-in/prebuilt-profile-catalog.pack`, with the directory JSON loader
as its fallback. 1.3.0 removed both.
[ADR 0077](../adr/0077-prebuilt-profile-catalog.md) records that design.

## Packaging boundary

Repository schemas remain reviewable source contracts under `docs/contracts`. Packaging may copy
the approved schemas into the bundle's `schemas/` directory, then emits a new bundle entry list and
release/install trust binding. Editing a workbook or loose JSON file never changes production
policy until the reviewed bundle and its external trust anchor are replaced together.
