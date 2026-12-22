# ADR 0088: Bind embedded IC files to the reviewed executable release

- Status: Accepted owner decision; local implementation awaits host verification.
- Date: 2026-11-30
- Owners: Product owner, architecture owner, release owner
- Risk: R3 trust and release policy; R2 adapter and build architecture
- Decision source: owner at 2026-11-30 08:22 (Asia/Taipei): 「另外 2 選 a」.
- Amended by: [ADR 0093](0093-source-size-shared-evaluation-and-retirement.md), old-format deletion moves into the switch change

## Context

Choice A binds the embedded IC files, their loader version and the executable
through the reviewed build and release identity. It replaces the external
`profile-bundle.json` and `package-trust-index.json` admission lists for built-in
IC files. Those lists do not become a second IC authority.
The outer release inventory, its hashes and independent regeneration remain.
This lane prepares the receipt. It does not switch the production catalog.

## Decision

Extend `eng/ic-tree/build_receipt.py`, which already emits the loader version
source. Do not introduce another generator or compiler. The emitted
`BuiltInIcTreeSource.LoaderVersion.cs` is a measured source file in the
repository. Every build regenerates it in staging and refuses a difference.
The existing formatter validates the complete IC tree and lock. The build
embeds its canonical UTF-8/LF copies, not checkout-specific CRLF bytes.
This preserves the existing H1/H3 normalization contract.

One deterministic UTF-8 JSON receipt is embedded beside those files in
`NvtFwCombiner.Infrastructure`. It has no BOM, machine path or timestamp.
Object keys are sorted. JSON uses two-space indentation, ASCII escapes and
one final LF. `Files` is strictly ordered by Unicode scalar path value.
Each entry records the relative path, byte length, raw SHA-256, H1 and lock
membership. Schema copies and the lock are included. The receipt excludes
itself. `SchemaVersion` is the supported IC schema version, currently `1`.
`LoaderSemanticVersion` is the exact existing semantic-version token from
`scripts/ic_files_refs.json`, currently `"1"`. It is not a product version.
`TreeDigest` and `UnitHashes` retain the existing H3 owner and meaning.

The existing embedded tree reader captures every resource once. It checks a
closed inventory, recomputes every raw length and SHA-256, and verifies order,
schema version, loader version, H1, lock and H3 before returning a capture.
Missing, added, changed, unordered, incompatible or empty input fails closed
with a typed refusal. There is no disk recovery or V2 fallback.
The capture also exposes SHA-256 of the exact embedded receipt bytes.
That digest is distinct from normalized H3 and capability/compilation identity.

The existing build target generates the files, receipt and loader constants
together before resource assignment. Generated files enter the normal MSBuild
clean inventory. Stale extra staging files fail closed and are never deleted by
the generator. `--check` regenerates receipt and loader
output twice in private staging and compares bytes. With output paths it also
compares the supplied build outputs, including staged embedded file bytes.
The build target runs this comparison before embedding. `verify.py --structure-only` invokes
this check through its structure-postcheck hook. It does not run dotnet.

Commander decision for lane `nfc-manif` on 2026-11-30: the package records
`embeddedIcReceiptSha256` only in the existing `.provenance.json` asset named
by the manifest's `provenanceAsset`, using its extensible top-level object.
The manifest, closed schema and strict reader retain the exact installed 1.2.x
shape, with no IC receipt member. `embeddedProfileCatalogSha256` and
`embeddedSchemaBundleSha256` remain required even after the old bundle loader
is deleted; they are release inventory fields, not a second active IC loader.
The packager regenerates the receipt from its exact reviewed source snapshot,
compares independent generation and queries the actual built executable using
`--embedded-ic-receipt-probe-v1`. The probe performs normal capture admission
and prints one path-free JSON line before catalog or UI initialization.
The recorded digest must match that executable. Both persisted-provenance checks
in the packager and standalone smoke repeat the comparison. Missing, malformed
or mismatched digests fail fresh version 1.3.0 and later packages, without a bypass.
`smoke-release.ps1` also checks provenance identity and its full subject inventory.
The existing published outer checksums cover the provenance file's own hash;
the in-package checksums continue to cover payload files and the manifest.
Managed verifiers consume the ZIP manifest, not the external provenance asset.
Existing provenance consumers read known identity/subject members and accept the
additional digest; no closed provenance DTO or schema is introduced.

Inspection of v1.2.0, v1.2.1 and v1.3.0-g.0 found no receipt field in their
packager, schema or reader; no package with it is known published and no reader
compatibility is retained for it. On 2026-11-30 the v1.2.2 GitHub tag query and
v1.3.0-g.0 release-by-tag query returned 404. Frozen, SHA-256-pinned schemas from
v1.2.0 and v1.2.1 validate the actual packager's schema 1.1 and 1.2 generation;
unknown-member and missing-retained-digest negatives protect this boundary.
The host must also run `scripts/test-legacy-package-verifier.ps1` against the
actual 1.3.0 candidate. Existing immutable Bootstrap and Launcher upgrade,
license and real-package checks remain release gates. No trust anchor changes.

## Migration and retained gates

### Temporary IC end-flag compatibility seam (2026-12-01)

The owner permits IC physical compilation to retain exactly the successful
legacy end-flag resolution produced by
`FirmwareFamilyResolutionDefinition.ResolveNvtEndFlag`. The sole permission
inventory remains `FirmwareNvtEndFlagMigration.LegacyCompatibilityFamilyIds`,
limited by ordinal family ID only, with no version bound. IC projectors carry
that typed result; they do not copy the inventory or decide eligibility again.
Explicit unresolved resolutions remain refused through the existing typed
compilation failure. Declared end-flag range and topology guards remain.
No profile declarations, bytes, reader diagnostics or execution routes change;
Merge and Replace continue to use V2.

**Deletion deadline:** remove after the runtime switch, in the immediately
following cleanup PR, before closing the IC-chain migration. This ADR owns the
milestone because it already owns the source switch and subsequent deletion.
The cleanup must migrate the remaining end-flag declarations through their
existing owner, remove this IC compatibility seam and remove its
`IcLegacyEndFlagSeamPinsTheExactV2InventoryUntilRuntimeSwitchCleanup` test in
the same change. Until then, the test pins all ten current family IDs: an added,
removed or silently grown entry fails and requires an admitted migration change,
never a routine expected-value update. The existing ADR 0076 empty-inventory
retirement gate for the shared reader compatibility remains in force.
This seam is not permission to switch a route or waive its other gates.

This PR retains all old files, pins, materialization, pack regeneration and
bundle checks. The production-switch PR changes all readers together to one
IC snapshot. Only the subsequent delete PR removes the old bundle manifests,
trust index, prebuilt pack, materializer, build admission identity, their
imports and obsolete package checks after production callers are gone.
The delete PR must update schemas, installer checks and package smoke together.
It cannot leave the old format as a fallback.

Keep the closed outer inventory, application SHA-256, `SHA256SUMS.txt`, SBOM,
provenance, release identity, independent regeneration and installed-file
verification. Keep required Golden execution, support policy, exact write
ranges and firmware/release owner gates. A receipt does not promote a route,
prove byte parity or turn unknown integrity into none.

## Scope of earlier decisions

- ADR 0015, "Declarative and trust boundary": replace only built-in JSON/bundle
  custody after the source switch. Keep one compiler/executor and all invariants.
- ADR 0018, "Decision": replace only the trusted bundle/profile source identity.
  Keep terminal runtime eligibility and fingerprint-bound execution.
- ADR 0040, "Cross-family references are exact and allow-listed" and "Full-image metadata declaration
  boundary": replace bundle/provider custody, not exact metadata ownership,
  prerequisite closure or explicit view/role declarations.
- ADR 0046, "CapabilityFingerprint", "CompilationFingerprint" and the semantic
  chain: use the true active IC source identity. Never substitute receipt digest
  for either semantic fingerprint.
- ADR 0075, Decision 2-4 and 7: retire bundle-layer loading with its old source.
  Keep bounded work, ordered atomic publication, cancellation and last-known-good.
- ADR 0077, Decisions 1-5 and 9: supersede external prebuilt-pack custody,
  compiled index/manifest-set binding and JSON fallback after migration.
  Retain deterministic regeneration, package correspondence and release gates.
- `profile-bundle-v1.md`, "Hash and trust model", "Build-bound built-in
  admission" and "Packaging boundary", and the trust-index contract's authority,
  registration, materialization and lifetime sections retire only with old callers.
- `release-manifest-v1.md` retains its installed-compatible shape and names
  provenance as the receipt digest owner with the executable comparison.
- ADR 0059 is already superseded by ADR 0080. This ADR neither revives its
  checkpoint nor replaces current approval rules.

## Known weakness and verification

The receipt is a consistency check, not an independent trust anchor.
A person who replaces both the embedded IC files and the embedded receipt
inside the executable is stopped only by the release identity.
A matching self-declared receipt cannot authorize an unreviewed executable.

Tests cover changed bytes, removed/added files, receipt order, loader/schema
mismatch, empty sets and byte-equal independent generation. Existing H1/H3,
normalization, immutable capture and package checks stay. Host build, analyzer,
package/single-file smoke, exact-head review and required owner gates remain
pending until executed on the integrated candidate.

## 2026-12-03 amendment

The ADR 0083 entry of this date adds one file entry, `licenses/Nvt.Core/LICENSE`,
to the 1.3.0 package and manifest schema. By owner decision, installed 1.2.x
verifiers no longer have to accept a 1.3.0 package. This replaces the statements
above about the installed 1.2.x shape for that entry only, and
`scripts/test-legacy-package-verifier.ps1` no longer gates 1.3.0. The receipt
stays in provenance and the manifest still has no receipt member.

## 2026-12-05 amendment: deletion points for the copies the switch keeps (proposed)

The runtime switch keeps parallel implementations for comparison and migration.
The milestones above cover the old source access and the temporary end-flag
seam. Other retained copies had no declared deletion point. This amendment
declares them. It takes effect only with owner approval of the switch pull
request.

Every copy below is removed or merged before the IC-chain migration closes. The
migration does not close while one of them remains. Each removal is a cleanup
change after the switch with its own review and byte evidence.

| Retained copy | Owner that stays | Deletion point |
| --- | --- | --- |
| V2 compiler frontend kept for comparison: definition normalization and binding, input geometry, initializer and operation lowering, composite bank orchestration, contract, view, metadata and output naming projection, and concrete V2 map-bound context paths | IC frontend and the shared Domain contracts | V2 retirement cleanup, after the old source access is gone |
| Second parsing of region kind, region owner and physical write constraint strings | One parser per vocabulary | The same V2 retirement cleanup. A parser still duplicated then is merged in that change |
| V2 General Merge saved rule parent construction | IC saved rule parents | Removed with the old source. On 2026-12-04 the owner accepted that 1.3.0 need not load saved Customized Merge rules from earlier versions: 「不用 可以 break changes」 |
| IC diagnostic projection of external invocation profiles | Profiles owns the canonical external command facts. The Application host invocation contract stays. The fixed command facts that `ExternalCombinerInvocationCatalog` holds today are not made final there | Before the migration closes, one declaration of these facts remains in Profiles and the second projection is removed |
| Two expansions of version declarations, in `scripts/ic_files_version_info.py` and `IcMetadataBinding.VersionInfo.cs` | Chosen by the cleanup change | One expansion is removed before the migration closes. Keeping both as an independent check needs a new owner decision recorded here |
