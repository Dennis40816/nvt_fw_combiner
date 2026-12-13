# ADR 0091: Saved Rule Earlier Published Parent Identities

Status: Superseded by [ADR 0015](0015-canonical-firmware-map-and-compiled-composition.md)
as amended on 2026-12-12 (v3 item 19). The
[1.3.0 contract](../contracts/saved-composition-rule-v2.md#exact-parent-binding)
retires the 1.2.1 NT51926 General Replace exception. The decision below was accepted on 2026-12-09.

Date: 2026-11-30

Amends: [ADR 0015](0015-canonical-firmware-map-and-compiled-composition.md),
Saved Rule parent binding only. All compiler, promotion and execution boundaries remain.

Approval: owner approval with the 1.14.0 x64 pull request. Owner decision 334
requires rules published by product 1.2.1 to remain usable after the tool upgrade.

## Context

The tool upgrade changes the NT51926 General Replace bundle hash. Its profile
bytes, family bytes, versions and selected map are unchanged. Exact comparison
against only the current bundle rejects the published 1.2.1 rule even though
its firmware authority is identical. The published identities are evidence at
commit `0cb57b907`, not identities inferred from a filename or successful output.

## Decision

The existing trusted registration owns a closed, ordered list of complete
earlier parent identities, each with its publishing product version. There is
no second registry. One Application matcher accepts the current complete identity
or an exactly declared earlier entry. Every declared entry must equal the
current profile id/version/SHA-256, family id/version/SHA-256 and map id; only
bundle id/version/SHA-256 may differ. An invalid entry refuses, with a typed failure,
every use that needs the exact parent of that registration: admission, draft loading,
inspection, planning, compilation and execution trust. Queries that do not need the
parent still answer. The entry is not ignored, and it does not affect another
registration. A test checks every declared entry.

A fork of a rule keeps the parent identity that its source recorded.

Admission, draft loading, trusted-published resolution and execution trust use
that matcher. Other identities retain their existing issue codes and text.
No version range, partial hash, similar profile or cross-IC substitution is allowed.
The only earlier entry is the 1.2.1 NT51926 General Replace parent. General Merge
has no earlier entries and retains its previously accepted 1.2.1 identities.

The document, recorded parent, canonical rule content hash and all other hash
definitions stay unchanged. Reports retain the rule's own parent. A separate
executing-current-parent identity is permitted only where the existing report
contract allows an additive projection without a schema change; otherwise the
implementation report must disclose that gap.

## Trust and limits

Trust is not weaker: the executing compiler receives the same exact profile
bytes, family bytes and map. The current installed bundle still passes its own
trust verification. An earlier bundle is not installed or executed, and no
processor authority is imported from it. Input narrowing, regions, half-open
ranges in their named address spaces, protected writes, unknown integrity,
POSTBUILD closure, promotion gates and the shared planner/executor remain.
Publication approval/evidence still belongs to the rule's exact recorded identity.

## Evidence and acceptance

Keep the original 1.2.1 literals unchanged. Test altered bundle/profile/family
hash digits and other identities, cross-registration refusal, invalid declared
profile/family hashes, General Merge's empty earlier list, complete output-byte
equivalence for current versus earlier parents, and recorded report provenance.
Build, analyzers and tests are host gates; this ADR does not claim they ran.

## Rejected options

- Ignoring bundle hashes globally would admit undeclared parents.
- Rewriting imported rules would change their canonical publication identity.
- A parallel registry or per-consumer compatibility comparisons would split trust ownership.
