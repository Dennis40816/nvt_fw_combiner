# ADR 0085: IC file identity, hashing, versioning, and Saved Rules

Use meaningful stable ids for IC files and Saved Rule bindings. Generate content
hashes with one formatting tool and load built-in IC data from a build-time
bundle. Reload only the affected custom IC units when custom sources change.
Use typed override files for workarounds. Introduce a new Saved Rule format
without migrating legacy v2 files, then preserve compatibility through versioned
migrations and retained id records. This is a proposed design for NFC 1.3.0 g.1
and g.2. It does not authorize product changes.

- Status: Proposed
- Date: 2026-11-28
- Owners: Product owner + architecture owner + firmware owner + release owner
- Source baseline: c3cc65875552ffa6b869b8f92e14f47722bedab0 on 1.3.0
- Decision source: owner directions relayed on 2026-11-28 at 00:21, 00:23,
  01:19, and 01:26
- Risk: R2 design review. Implementation changes built-in admission and
  firmware-affecting configuration and retains the applicable R3 gates.
  Changes to synchronization or verifier authority also retain the
  governance-owner gate.
- Proposed amendments on acceptance: ADR 0015, ADR 0046, ADR 0068, and ADR 0077,
  limited to the decisions listed under "Effects on earlier decisions"
- Supersedes: None while Proposed

## Context and authority

The owner supplied these requirements:

- At 00:21, automate formatting and hashing. Define every hash purpose and
  account for loading time.
- At 00:23, detect differences between sources and a derived bundle. Reload
  and recompute only the affected part.
- At 01:19, limit user edits to a separate custom folder. Keep built-in IC
  packing at build time. Replace Saved Rule v2 without migration. Make this
  the last incompatible Saved Rule change. Add typed General Merge output
  length.
- At 01:26, represent temporary workarounds as typed override files.

These directions fix the product boundaries below. Open implementation choices
have recommended defaults under "Open questions". Those recommendations are
not accepted decisions.

The existing prebuilt pack carries admitted raw manifests and profile/family
documents. It does not carry normalized definitions or compiled IC units.
The generator admits documents through the production loader before encoding
them. See [ADR 0077](0077-prebuilt-profile-catalog.md), decision 1,
[PrebuiltProfileCatalogGenerator](../../eng/prebuilt-profile-catalog/PrebuiltProfileCatalogGenerator.cs),
and [PrebuiltProfileCatalogFormat.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/PrebuiltProfileCatalogFormat.cs).
Moving compilation into the bundle is therefore a proposed extension, not a
description of the current pack.

The current built-in registry selects the accepted pack or full JSON admission
once per process. See
[BuiltInV2BundleRegistry in BuiltInV2Bundle.cs](../../src/NvtFwCombiner.Infrastructure/Composition/BuiltInV2Bundle.cs),
lines 37-54. The current specification permits catalog replacement only through
the Application Reload Catalog command and forbids filesystem watching.
See [SPEC.md](../../SPEC.md), "Capability authority, admission, and portable
onboarding". Custom-folder automatic reload needs an explicit scoped amendment
on acceptance. It is not current built-in behavior.

The source already has a restricted YAML reader and an opaque kind/id index.
They do not establish the new document vocabulary or migrations. See
[RestrictedYamlReader](../../src/NvtFwCombiner.Profiles/IcFiles/RestrictedYamlReader.cs)
and [IcFileIdIndex](../../src/NvtFwCombiner.Profiles/IcFiles/IcFileIdIndex.cs).

### Semantic owners

This proposal extends the existing owners:

| Responsibility | Owner and disposition |
| --- | --- |
| File shapes and versions | Contracts owns DTOs and schemas. Extend the versioned contracts. |
| Id resolution, firmware validation, and compilation | Profiles and pure Domain types own meaning. Extend that path, including Profiles/IcFiles. Reject a second compiler in the formatter or bundle reader. |
| Reload publication, diagnostics, and run admission | Application owns the use case through typed ports. Extend catalog publication and immutable run snapshots. |
| File snapshots, watching, bundle encoding, and storage | Infrastructure implements adapters. It does not decide firmware meaning or support. |
| CLI and UI | Render the same typed results and invoke the same use cases. They do not resolve ids or recompute firmware policy. |
| Repository-derived writes | Extend ADR 0068's synchronization ownership. Do not add another independent writer for lock files or projected hash pins. |

The current boundaries and consumers are documented in
[ADR 0015](0015-canonical-firmware-map-and-compiled-composition.md),
[ADR 0046](0046-capability-and-compilation-fingerprint-boundary.md),
[ADR 0068](0068-derived-file-synchronization.md), and
[SavedRuleDocumentLifecycleUseCase](../../src/NvtFwCombiner.Application/Authoring/SavedRuleDocumentLifecycleUseCase.cs).
This owner search is design evidence. Implementation still needs admission
fields and review on its actual diff under
[ADR 0080](0080-governance-reset.md) and the
[development workflow](../governance/development-execution-workflow.md#admission).

## Identity and formatting

An id names a concept. It never names the concept's current bytes.

- IC, layout, region, field, rule, setting, plan, naming rule, part, definition,
  and tool invocation ids use meaningful names.
- A hash, generated sequence number, or positional name such as
  range-steps-3-from is not an authored id.
- References use stable ids. They do not copy a referenced document's hash.
- Renaming a file can change its content closure key without changing its ids.
- A hash match proves content equality within its defined input domain. It
  does not declare IC support, firmware family, topology, or Golden evidence.

The proposed command is:

    ic-files fmt

It formats the source files, validates references, and updates generated hash
data. It fixes field order, indentation, and hexadecimal case. It produces
deterministic UTF-8 files with LF line endings. The exact formatting profile is
versioned with the tool. The current
[.gitattributes](../../.gitattributes) already declares LF for YAML.

CI uses the proposed check mode:

    ic-files fmt --check

Check mode writes nothing. It fails if formatting, the source inventory, hashes,
or dependency records differ from the tool's output. A second formatting run
must produce no change. The repository command must use the synchronization
owner described by ADR 0068 rather than maintain duplicate write logic.

Human-authored files in ic/, parts/, rules/, definitions/, and tools/ contain no
hash fields. The generated lock file owns source digests. Two machine-written
fields are explicit exceptions outside those source classes: an override's H6
base and a Saved Rule's saved H3 observation. People do not type either value.

Do not hash individual regions, fields, steps, or checks as new admission
artifacts. H1 already covers their source bytes. Do not put content hashes
inside ids. Tool declarations select an approved tool version or invocation.
Executable pins remain in the external-tool authority, not copied into the new
YAML tool declaration.

That last rule is proposed deduplication. Current tooling also checks a
postbuild catalog executableSha256 against the tool manifest. See
[scripts/external_tool_policy.py](../../scripts/external_tool_policy.py),
lines 252-255. It would be incorrect to claim that today's executable pin
exists only in external-tools manifests.

## Hash and dependency table

H1, H3, H4, H5, and H6 use SHA-256 with 64 lowercase hexadecimal characters.
H2 is a dependency record, not a hash. This rule covers IC artifact identities.
It does not replace firmware CRC, MD5, SHA-1, or footer algorithms.

| Key | Covered content | Algorithm | Producer | Checker and mismatch result | Storage | Recompute trigger |
| --- | --- | --- | --- | --- | --- | --- |
| H1: source file | Exact bytes of each YAML source file. Custom override files are included as sources of an effective custom unit. No semantic normalization precedes hashing. | SHA-256 over raw bytes | ic-files fmt for authored lock data. The runtime computes observed H1 values from custom snapshots. | CI checks the generated inventory and digest. The custom loader detects changed, added, or removed sources and rebuilds only affected units. Built-in H1 values are checked at build time. | Generated ic-files.lock.yaml, one path and sha256 record per file. Also carried in the bundle. | Any byte change, including formatting or schema-version. A new path changes inventory. Removal invalidates dependants. |
| H2: dependencies | Which source files each file or IC compilation root uses, resolved from stable ids. Include every dependency the compiler actually consumes. | None | The formatter/build compiler resolves references through the canonical owner. Runtime resolution updates the custom graph after changes. | CI checks equality with resolved references. Runtime uses the graph to find affected roots. It never trusts a stale graph to omit validation of new references. | Each lock record's uses list and the bundle's dependency records | Any added, removed, renamed, or redirected reference or compilation root |
| H3: IC unit | One IC compilation root's complete transitive source closure. It includes the IC source, selected rule definitions, parts, definitions, tools, and effective overrides that the unit consumes. Hash the path-ordered H1 records together with the loader semantic version. | SHA-256 over a versioned deterministic envelope. Exact framing is an open question. | One bundle/compiler implementation at build time and during custom partial recomputation | Compare observed H3 with the cached unit. A change requires recompilation. A Saved Rule compares its saved H3 only to report content change. | One value per IC unit in the bundle or custom cache. A saved observation is also stored in the new Saved Rule. | Any closure H1 or membership change, including rule/tool dependencies, or a loader semantic version change |
| H4: bundle body | Exact serialized body bytes. Exclude the header field that stores the digest. | SHA-256 over raw body bytes | Bundle encoder | Runtime validates body length and digest before decoding. Packaging and smoke validate the candidate bundle. Reject corrupt content. Recovery for a built-in pack is an open question. | Bundle header | Any body byte change |
| H5: built-in source set | Exact generated lock-file bytes, including the closed source inventory, H1 records, and H2 records | SHA-256 over raw lock bytes | Build-time metadata generation | Runtime compares the bundle's lock digest with the build-recorded value. This identifies the built-in source set. It does not alone authenticate arbitrary serialized compiled units. | AssemblyMetadata, using the build-identity location currently occupied by NfcBuiltInManifestSetSha256. The new bundle/identity format must distinguish the changed digest domain. | Any lock-file byte change |
| H6: override base | The unmodified built-in H3 on which an override depends, one record for each affected built-in IC | A recorded SHA-256 value copied from that built-in H3. It is not another hash of the hex text. | ic-files fmt fills the initial value. An explicit base-review operation is needed to replace an existing value. | Compare with the current built-in H3 before applying the override. On mismatch, warn and withhold automatic application to the new base. | The override file's base records | An accepted change to the built-in closure or loader semantics requires base review and regeneration. Ordinary fmt must not erase the mismatch. |

H3 is a cache key for a definition unit, not a cached run's output identity.
Per-run inputs, topology, mappings, and output initialization still pass through
the shared planner and executor. A unit's closure must include all declared
rules that it caches. A rule stored outside an IC file must not escape H3 just
because the authored reference points from the rule toward the IC.

The loader semantic version changes when parsing, migrations, schema
interpretation, dependency resolution, validation, or lowering can change a
compiled result. It is not inferred from the application version. The
envelope's exact encoding and semantic-version governance remain open.

For example, changing definitions/dpcmi.yaml changes H1 for that file. H2
identifies all IC units that use it. Only those H3 values and compiled units
are recomputed. A comment-only edit also changes H1 and H3 under the raw-byte
rule. Stable ids still resolve.

## Disposition of the draft's 23 existing hash uses

This audit uses c3cc658, not the draft's earlier e8f7557 baseline. Each row
names current code and then the proposed disposition. It is not an assertion
that the replacement already exists. The draft grouped rows 17-19 without
individual labels. Those three rows below identify the observed tool boundaries
without claiming to recover an unpublished original suborder.

| No. | Current file and type | Current purpose at the source baseline | Proposed disposition |
| --- | --- | --- | --- |
| 1 | [Infrastructure/Bundles/ProfileBundleFileSnapshot.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundleFileSnapshot.cs), ProfileBundleFileSnapshot | Hashes raw entry bytes and compares them with the manifest entry ContentHash before use. | Replace IC-source entry pins with H1 and closed inventory validation. Do not remove byte admission before the new path is verified. |
| 2 | [Infrastructure/Bundles/ProfileBundleEntryArrayHasher.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundleEntryArrayHasher.cs), ProfileBundleEntryArrayHasher. [ProfileBundleManifestNormalizer.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundleManifestNormalizer.cs), ProfileBundleManifestNormalizer | Hashes the sorted entry-array RFC 8785 projection and checks manifest ContentHash. | Replace the IC bundle's entry-array identity with H1/H2 lock data and H5. This changes the digest domain. |
| 3 | [Infrastructure/Bundles/ProfileBundleLoader.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundleLoader.cs), ProfileBundleTrustAnchor. [ProfileBundlePackageTrustIndex.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundlePackageTrustIndex.cs), ProfileBundlePackageTrustIndexLoader | Compares manifest ContentHash with the expected bundle hash supplied through the package trust index. | Retire this IC trust-index anchor only when the build-bound replacement is admitted. H1 is content evidence. H5 and the resolved bundle binding must supply build provenance. |
| 4 | [Infrastructure/Bundles/ProfileBundlePackageTrustIndex.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/ProfileBundlePackageTrustIndex.cs), ProfileBundlePackageTrustIndexLoader. [AcceptedPrebuiltProfileCatalog.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/AcceptedPrebuiltProfileCatalog.cs), AcceptedPrebuiltProfileCatalog | Hashes the entire raw trust-index snapshot and compares it with build metadata and the pack header. | Replace the IC trust-index file digest with H5. No parallel IC trust-chain file is proposed. |
| 5 | [Infrastructure/Bundles/BuiltInProfileBuildAdmissionIdentity.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/BuiltInProfileBuildAdmissionIdentity.cs), BuiltInProfileBuildAdmissionIdentity. [NvtFwCombiner.ProfileAdmissionIdentity.targets](../../eng/prebuilt-profile-catalog/NvtFwCombiner.ProfileAdmissionIdentity.targets), metadata emission | Hashes the canonical ordered array of bundleDirectory and raw manifestSha256. Stores NfcBuiltInManifestSetSha256. | Use H5 over lock bytes in this metadata mechanism. Reusing the location does not preserve today's manifest-set hash meaning. Version the acceptance contract. |
| 6 | [Infrastructure/Bundles/PrebuiltProfileCatalogCodec.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/PrebuiltProfileCatalogCodec.cs), PrebuiltProfileCatalogCodec. [AcceptedPrebuiltProfileCatalog.cs](../../src/NvtFwCombiner.Infrastructure/Bundles/AcceptedPrebuiltProfileCatalog.cs), AcceptedPrebuiltProfileCatalog | Checks body and carried raw manifest/document digests. Acceptance also binds the build identity and exact inventory. | Extend the pack with H3 units and H4 body integrity. Preserve build provenance and invariant validation. Compiled-unit serialization and its trust binding remain open. |
| 7 | [Infrastructure/ExternalTools/BuiltInPostbuildProfileCatalog.cs](../../src/NvtFwCombiner.Infrastructure/ExternalTools/BuiltInPostbuildProfileCatalog.cs), BuiltInPostbuildProfileCatalog. [FlashMaps/BuiltInTpFlashMapCatalog.Loader.cs](../../src/NvtFwCombiner.Infrastructure/FlashMaps/BuiltInTpFlashMapCatalog.Loader.cs), BuiltInTpFlashMapCatalog. [Capabilities/BuiltInCanonicalCapabilityPolicy.cs](../../src/NvtFwCombiner.Infrastructure/Capabilities/BuiltInCanonicalCapabilityPolicy.cs), BuiltInCanonicalCapabilityPolicy | Pins three JSON catalogs. Postbuild and flash-map use newline-normalized UTF-8 byte hashing. Capability policy uses exact bytes through [PinnedJsonCatalogLoader](../../src/NvtFwCombiner.Infrastructure/PinnedJsonCatalogLoader.cs). That normalization is not JCS. | Leave these pins unchanged in g.1. A later admitted conversion to IC YAML must include its source in H1/H3. |
| 8 | [Profiles/V2/TrustedProfileBundleCatalogFactory.cs](../../src/NvtFwCombiner.Profiles/V2/TrustedProfileBundleCatalogFactory.cs), TrustedProfileBundleCatalogFactory. [CompositionProfileNormalizer.CompilationContext.cs](../../src/NvtFwCombiner.Profiles/V2/CompositionProfileNormalizer.CompilationContext.cs), CompositionProfileNormalizer | Resolves and validates the profile's exact familyContentHash reference. | Remove this cross-document hash from the new authored format. Resolve stable ids and bind the complete source closure through H3. Preserve family facts in the IC definition. |
| 9 | [Domain/Firmware/FirmwareMapResolutionResult.Fingerprint.cs](../../src/NvtFwCombiner.Domain/Firmware/FirmwareMapResolutionResult.Fingerprint.cs), FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap | ResolutionFingerprint includes family.content-hash, map, topology, artifacts, metadata, predicates, and fact provenance. Existing format ids are v1/v2. | Change the family-source input to H3 and advance the fingerprint format. Retain the other inputs. Calling this unchanged would be wrong. |
| 10 | [Domain/Composition/CompiledComposition.Fingerprint.cs](../../src/NvtFwCombiner.Domain/Composition/CompiledComposition.Fingerprint.cs), CompiledComposition. [CompiledComposition.LogicalOutputFingerprint.cs](../../src/NvtFwCombiner.Domain/Composition/CompiledComposition.LogicalOutputFingerprint.cs), same type | Map-bound CompilationFingerprint separates unbound v5 from capability-bound v7. Logical output has unbound v1 and capability-bound v3. Unbound paths include bundle/entry hashes directly. Bound paths use CapabilityFingerprint and the resolved or logical compilation context. | Replace the affected definition-source inputs with H3 and advance affected wire formats. Preserve exact plan, initializer, mapping, processor, and capability bindings. Do not replace the whole fingerprint with H3. |
| 11 | [Application/Capabilities/CapabilityDefinitionFingerprint.cs](../../src/NvtFwCombiner.Application/Capabilities/CapabilityDefinitionFingerprint.cs), CapabilityDefinitionFingerprint | Hashes route, definition id/version, trustedDefinitionSha256, allowed maps, compiler semantic id, and semantic bindings. | Feed the applicable H3-based definition identity into the reviewed contract and version the fingerprint format. Retain route and semantic constraints. Review and repin dependent policy evidence. |
| 12 | [Domain/Composition/RuntimeReferenceBankReplaceV2CompilationContext.cs](../../src/NvtFwCombiner.Domain/Composition/RuntimeReferenceBankReplaceV2CompilationContext.cs), BankReferenceReplaceDefinition. [CanonicalDynamicRouteInventory.Banks.cs](../../src/NvtFwCombiner.Infrastructure/Composition/CanonicalDynamicRouteInventory.Banks.cs), CanonicalDynamicRouteInventory | ContentHash is composite. It binds layout and local sources, their profile/version/bundle/entry/family/member/map identities, compiler semantics, and applicable local range/finalization data. | Replace obsolete source-hash inputs with the relevant H3 values. Keep both parent roles and all composition constraints. Version the changed identity. A single H3 cannot replace this composite definition hash. |
| 13 | [Application/Authoring/SavedRuleLifecycle.cs](../../src/NvtFwCombiner.Application/Authoring/SavedRuleLifecycle.cs), SavedRuleParentIdentity and SavedRuleExecutionIdentity. [SavedCompositionRuleV2Admission.cs](../../src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.cs), SavedCompositionRuleV2Admission | Legacy v2 binds exact bundle/profile/family ids, versions, and hashes plus mapId. Admission rejects a different parent. [SavedCompositionRuleV2ContentHasher](../../src/NvtFwCombiner.Application/Authoring/SavedCompositionRuleV2ContentHasher.cs) separately hashes semantic JSON excluding root displayName. | Replace the file format without migration. Stable ids become lookup bindings. Saved H3 supplies only a content-change notice. Do not confuse the parent-binding change with rule revision evidence or run fingerprints. |
| 14 | [Domain/Firmware/FirmwareMapResolutionInputs.cs](../../src/NvtFwCombiner.Domain/Firmware/FirmwareMapResolutionInputs.cs), FirmwareArtifactPayload. [Application/Authoring/FileStamp.cs](../../src/NvtFwCombiner.Application/Authoring/FileStamp.cs), FileStamp. [CompositionRunService.Inputs.cs](../../src/NvtFwCombiner.Application/Composition/CompositionRunService.Inputs.cs), CompositionRunService | Hashes immutable full input bytes. Execution compares the accepted FileStamp with the bytes it reads. | Keep unchanged. This prevents source changes from silently altering an accepted run. |
| 15 | [Application/Composition/CompositionRunService.Hashing.cs](../../src/NvtFwCombiner.Application/Composition/CompositionRunService.Hashing.cs) and [CompositionRunService.cs](../../src/NvtFwCombiner.Application/Composition/CompositionRunService.cs), CompositionRunService | Hashes complete output/delivery bytes and checks output writer receipts against canonical size, name, and SHA-256. | Keep unchanged. IC format migration does not authorize different output bytes. |
| 16 | [Domain/Composition/MutationRecord.cs](../../src/NvtFwCombiner.Domain/Composition/MutationRecord.cs), MutationRecord. [CompositionRunService.OutputDifferenceBytes.cs](../../src/NvtFwCombiner.Application/Composition/CompositionRunService.OutputDifferenceBytes.cs), CompositionRunService. [OutputDifferenceReplaySegment.cs](../../src/NvtFwCombiner.Application/Composition/OutputDifferenceReplaySegment.cs), OutputDifferenceReplaySegment | Records before/after range digests. Difference replay verifies the corresponding byte slices. | Keep unchanged, including exact write-range auditing. |
| 17 | [Infrastructure/ExternalTools/ExternalCombinerToolResolver.cs](../../src/NvtFwCombiner.Infrastructure/ExternalTools/ExternalCombinerToolResolver.cs), ExternalCombinerToolResolver. [scripts/external_tool_policy.py](../../scripts/external_tool_policy.py), external_tool_policy module | Checks executable bytes against the approved external-tool manifest and related catalog pins. | Keep external executable verification. New tool YAML references the existing approved tool authority instead of copying a pin. |
| 18 | [Infrastructure/ExternalTools/ToolchainRuntimeCandidateInspector.cs](../../src/NvtFwCombiner.Infrastructure/ExternalTools/ToolchainRuntimeCandidateInspector.cs), ToolchainRuntimeCandidateInspector. [Configuration/ToolchainRuntimeConfigurationStorage.cs](../../src/NvtFwCombiner.Infrastructure/Configuration/ToolchainRuntimeConfigurationStorage.cs), ToolchainRuntimeConfigurationStorage | Hashes the selected runtime snapshot and persists the typed runtime selection with its Sha256. It does not establish an IC source identity. | Keep unchanged. |
| 19 | [Infrastructure/ExternalTools/ExternalRuntimeDeployment.cs](../../src/NvtFwCombiner.Infrastructure/ExternalTools/ExternalRuntimeDeployment.cs), ExternalRuntimeDeployment. [WindowsRuntimeTrustProbe.cs](../../src/NvtFwCombiner.Infrastructure/ExternalTools/WindowsRuntimeTrustProbe.cs), WindowsRuntimeTrustProbe | Checks executable/runtime snapshot hashes before staged deployment. The Windows probe checks exact runtime bytes before and after Authenticode verification. Hash equality and signature trust are separate checks. | Keep unchanged. |
| 20 | [Application/ExternalTools/LegacyCombinerPostbuildPlanCompiler.Fingerprint.cs](../../src/NvtFwCombiner.Application/ExternalTools/LegacyCombinerPostbuildPlanCompiler.Fingerprint.cs), LegacyCombinerPostbuildPlanCompiler. [RuntimeReferenceCompilationProof.cs](../../src/NvtFwCombiner.Application/Capabilities/RuntimeReferenceCompilationProof.cs), RuntimeReferenceCompilationProof | Hashes selected plan semantics and maximum write authority. Reviewed and runtime proof bindings are compared as detailed below. | Keep the plan fingerprint and its comparison. Preserve selector, capacity, command order, block mappings, and write sections when changing source representation. |
| 21 | [scripts/output_baseline.py](../../scripts/output_baseline.py), CanonicalInputs, CliExecutor, and compare | G0 recipes/evidence bind capabilityFingerprint. Execution checks the runtime capability identity and hashes each complete output. | Rebind definition fingerprints through reviewed baseline regeneration. Compare every output hash with the prior baseline. Changed fingerprints do not authorize changed expected bytes. |
| 22 | [scripts/canonical_golden_validation.py](../../scripts/canonical_golden_validation.py), validate_canonical_golden and validate_canonical_release_allowlist. [scripts/package.ps1](../../scripts/package.ps1), package checks | Checks declared artifact, private fixture, manifest, and release-allowlist byte identities. Some evidence also binds route capability fingerprints. | Keep independent Golden artifact/expected-output hashes and difference bounds. Review affected route bindings separately. Do not regenerate independent expectations to match the new implementation. |
| 23 | [Domain/Firmware/Integrity/VendorFooterCalculator.cs](../../src/NvtFwCombiner.Domain/Firmware/Integrity/VendorFooterCalculator.cs), VendorFooterCalculator. [VendorFooterBuilder.cs](../../src/NvtFwCombiner.Domain/Firmware/Integrity/VendorFooterBuilder.cs), VendorFooterBuilder | The sha256 calculator hashes the declared covered firmware bytes and supplies footer digest bytes. The same calculator owner also supports checksum32, crc32, md5, and sha1. | Keep unchanged. These are firmware integrity semantics, not IC-file admission hashes. |

### Row 20: traced comparison

The current producer is
[LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint](../../src/NvtFwCombiner.Application/ExternalTools/LegacyCombinerPostbuildPlanCompiler.Fingerprint.cs),
line 17. Its framed v1 input includes the profile and tool binding, selected
plan selector, capacity, ordered commands, block sources and ranges, and
planner-derived allowed write sections.

The reviewed-definition path is
[CanonicalDynamicRouteInventory](../../src/NvtFwCombiner.Infrastructure/Composition/CanonicalDynamicRouteInventory.cs):
line 441 computes the plan-template digest, line 360 adds the postbuild-plan
semantic binding, and the route construction passes semantic bindings into
[CapabilityDefinitionFingerprint.Compute](../../src/NvtFwCombiner.Application/Capabilities/CapabilityDefinitionFingerprint.cs).

The execution path is
[RuntimeReferenceCompilationProof.CreateLegacyPostbuild](../../src/NvtFwCombiner.Application/Capabilities/RuntimeReferenceCompilationProof.cs).
It checks the exact compiled processor, tool binding, topology, profile-owned
plan, and write authority. Line 109 computes the reviewed plan-template digest.
Line 143 returns the postbuild-plan semantic binding after checking the proof
against the exact CompilationFingerprint.

The comparison is
[CanonicalCapabilityCompilationContract in CanonicalDynamicCapabilityModels.cs](../../src/NvtFwCombiner.Application/Capabilities/CanonicalDynamicCapabilityModels.cs),
lines 290-312. It obtains the runtime proof's bindings, normalizes the set, and
uses SequenceEqual against the reviewed semantic-binding set. A mismatch throws
and rejects compilation admission. The digest is not merely logged. This
implements the plan-proof boundary of
[ADR 0046](0046-capability-and-compilation-fingerprint-boundary.md).

## Built-in and custom sources

Built-in IC sources are reviewed repository inputs. Only the build compiles
and packs them. The app consumes that build's bundle and does not edit or watch
installed built-in source copies. A custom folder is a separate input authority.
It can contain custom IC source sets and override files.

The following rules apply to custom content:

- Reload and partial recomputation apply only to the custom folder.
- Resolve and validate custom data through the same Profiles compiler.
- Keep built-in units and their source identity separate from custom units.
- Mark every output and report produced with custom IC files as "Custom IC
  files". With overrides, also mark "Overrides applied".
- Record the selected source origin, stable ids, effective H3, and applied
  override details in run provenance.
- Such output claims no built-in Golden support. Equal hashes, copied ids,
  or a valid schema do not transfer built-in support or evidence.

These markings are provenance. They do not change firmware payload bytes.
Any output-name marker must follow the admitted naming policy. Collision and
selection behavior between built-in and custom ids is an open question.

## Override files

An override is a small typed change to a named built-in base. It is not a copy
of an entire IC document and does not replace a layout, rule, or region.
Store it only in the custom folder.

Each file declares its own meaningful id, schema-version, and H6 base records.
Each change declares:

- The IC id and any required layout id.
- The region, field, or setting id that owns the target.
- One schema-allowlisted typed field and its typed replacement value.
- A non-empty reason for that individual change.

The schema must enumerate overridable fields and their types. There is no
unrestricted property path, arbitrary object replacement, script, executable
path, or catch-all parameter bag. Type validity does not bypass range,
reference, overlap, processor, or other firmware validation.

The loader first resolves ids and checks H6 against the unmodified current
built-in H3. A mismatch reports "Override base changed. Review the override
before applying it to this base." Show the override id, IC id, expected H3,
and observed H3. Do not silently apply it to the new base. Do not refresh H6
as a side effect of opening the file or ordinary formatting.

An unresolved id, wrong type, or failed effective-unit validation rejects the
candidate. Keep the last good custom generation and report the problem. If no
good generation exists, the affected custom selection cannot build. Never
substitute a similarly named IC or fall back to a built-in selection silently.
Retaining a last good overridden unit also retains its exact base. Do not
combine an old override with the new built-in base. If that old base is no
longer available and admitted, require base review before another custom build.

For each applied override, the output report records its id, target ids,
field, old value, new value, and reason. Its file H1 contributes to the
effective custom H3. H6 still names the unmodified built-in base, so this does
not create a hash cycle. Override files follow custom reload and migration.
Conflict policy and deliberate base acceptance remain open choices.

## Schema versions and retained ids

Every IC file, override file, and new Saved Rule carries schema-version.
Reusable source documents must also declare the version needed to interpret
them. The new format starts at schema-version 1. A content revision is not a
schema version, and neither is an id.

For each document kind, the loader uses explicit adjacent migration steps:

    vN -> vN+1 -> ... -> current

Each step validates its input shape, transforms an in-memory representation,
and validates its output shape. Missing steps or a version newer than the
loader supports produce a clear unsupported-version error. H1 always covers
the original file bytes. Migration never rewrites the source file. Saving an
explicitly edited working copy is a separate user action.

Every future loader must still read every released version of the new format
family. This is the compatibility promise behind "last breaking change".
It does not promise that an old application can read a future schema.

Renamed ids retain a typed alias from the old id to the canonical id. Removed
ids retain a deprecation record with a reason and any valid replacement.
Do not recycle an old id for a different meaning. Resolve an alias only within
its declared kind and scope. Reject cycles, ambiguous targets, or a replacement
that does not meet the requested type. A deprecation record without a usable
replacement gives an actionable error rather than a guessed mapping.

These are name-compatibility records. They do not transfer firmware facts,
support, or evidence. The map-bound firmware fact aliases of
[ADR 0017](0017-map-bound-fact-aliases.md) remain a separate authority.

## Saved Rule format design

This section specifies a future format. It adds no parser, schema, sample
fixture, or migration code in this documentation change.

### Current owner and versions

The current wire contract is
[saved-composition-rule-v2.md](../contracts/saved-composition-rule-v2.md) and
[saved-composition-rule-v2.schema.json](../contracts/saved-composition-rule-v2.schema.json).
It uses schemaVersion "2.0". The historical
[saved-composition-rule-v1.schema.json](../contracts/saved-composition-rule-v1.schema.json)
is a different, retired format.

The current owners and consumers are:

- Application's
  [SavedRuleLifecycle.cs](../../src/NvtFwCombiner.Application/Authoring/SavedRuleLifecycle.cs)
  owns parent identity, rule execution identity, and Draft/publication policy.
  [SavedRuleDocumentLifecycleUseCase](../../src/NvtFwCombiner.Application/Authoring/SavedRuleDocumentLifecycleUseCase.cs)
  owns save admission through storage and identity-reader ports.
- Infrastructure's
  [SavedCompositionRuleV2Schema](../../src/NvtFwCombiner.Infrastructure/Contracts/SavedCompositionRuleV2Schema.cs)
  owns embedded schema validation.
  [SavedCompositionRuleV2Admission](../../src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.cs)
  and its
  [General Replace part](../../src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.GeneralReplace.cs)
  enforce exact-parent admission.
- [SavedRuleV2Inspector](../../src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2Inspector.cs),
  [SavedRuleV2GeneralMergeDraftLoader](../../src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralMergeDraftLoader.cs),
  and [SavedRuleV2GeneralReplaceDraftLoader.cs](../../src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralReplaceDraftLoader.cs)
  inspect and project into the shared typed authoring drafts.
  [BuiltInSavedRuleAuthoring](../../src/NvtFwCombiner.Infrastructure/Composition/BuiltInSavedRuleAuthoring.cs)
  resolves registered parents for callers.
- [SavedRuleDocumentIdentityReader](../../src/NvtFwCombiner.Infrastructure/Files/SavedRuleDocumentIdentityReader.cs)
  extracts a schema-valid identity.
  [SavedRuleDocumentStorage](../../src/NvtFwCombiner.Infrastructure/Files/SavedRuleDocumentStorage.cs)
  implements controlled storage.
  [SavedRuleCliCommandHandler](../../src/NvtFwCombiner.Cli/SavedRuleCliCommandHandler.cs)
  is a consumer, not the policy owner.

[SavedRuleSchemaVersionGate](../../src/NvtFwCombiner.Infrastructure/Composition/SavedRuleSchemaVersionGate.cs)
accepts only "2.0" and explicitly rejects legacy "1.0".
[SavedRuleV121ParentBindingCompatibilityTests](../../tests/NvtFwCombiner.Bootstrap.Tests/SavedRuleV121ParentBindingCompatibilityTests.cs)
contains literal v1.2.1 parent bindings for the current v2 format. Product
v1.2.1 is not Saved Rule schema v1.

### New bindings

The new format family starts at schema-version 1. Its envelope must distinguish
it from both legacy v1 and v2. The proposed discriminator and serialization
are listed under "Open questions".

The document contains:

| Field or group | Type and meaning |
| --- | --- |
| Format identity | A fixed format discriminator and schema-version 1. This is not legacy schemaVersion "1.0". |
| Saved Rule identity | A meaningful Saved Rule id. Preserve a separate content revision for immutable publication and historical reports. |
| Bindings | Stable IC id, source rule id, layout id, and all referenced setting ids. The Saved Rule's own id and its source rule id are distinct roles. Source-origin selection follows the decision required by open question 4. |
| Settings | Values keyed by setting id, validated against the referenced typed setting declaration. No positional binding. |
| Authored mappings | Stable mapping/slot/region ids and typed source/target ranges required by the workflow. Preserve named address spaces and half-open ranges. |
| General Merge initializer | Explicit typed output length and fill byte, recorded as part of the authored rule. General Replace obtains length and initial bytes from its required immutable Reference. |
| Saved content observation | The applicable H3 at save time, generated by the save path. It is diagnostic data, not a parent identity or permission. |

H3 is never a lookup key. On open, migrate the supported schema in memory,
resolve each stable binding, apply retained aliases, and validate the complete
typed result through the shared compiler. Compare saved H3 with current
effective H3 after resolution. A mismatch shows "IC content changed since this
rule was saved." It does not by itself reject loading, alter ids, or rewrite
the saved observation.

Content changes can still make a mapping or setting invalid. Such failures
report their actual typed constraint. H3's notice-only role does not waive
compiler validation, exact accepted-run fingerprints, or support/evidence
admission.

An unresolved binding reports the document field, id kind, original id,
selected source origin, and any alias/deprecation result. For example:
"Cannot resolve layout id 'normal-flash' for IC 'nt51927'. The id was removed
without a compatible replacement." No fallback by display name, hash,
filename, array order, or approximate match is allowed.

Stable ids provide portability, not trust. Opening or migrating a Saved Rule
does not import approval, promote custom content, or make it a built-in rule.
Keep immutable publication and historical run provenance separate from
mutable file lookup. The precise new publication-hash projection is an open
question rather than an implicit reuse of the legacy v2 hasher.

### General Merge output length

Add the owner-approved typed output-length setting to the new IC/rule
vocabulary. Do not carry a pending-owner-approval marker for this setting.
Use the current initializer semantics and preserve output bytes.

The existing
[Domain GeneralMergeOutputInitializer](../../src/NvtFwCombiner.Domain/Composition/GeneralMergeOutputInitializer.cs)
requires a positive byte capacity no greater than int.MaxValue and defaults
an omitted fill byte to 0x00.
[GeneralMergeDraftState.cs](../../src/NvtFwCombiner.Application/Authoring/GeneralMergeDraftState.cs)
parses the typed authoring input. Current v2 Saved Rules already carry
imageInitialization.capacity and fillByte under
[the v2 contract](../contracts/saved-composition-rule-v2.md).
The new declaration exposes these existing semantics in the new format.
It does not introduce a second output-sizing algorithm or an out-of-band
override of a loaded rule.

### Legacy v2 rejection and future compatibility

Legacy v2 Saved Rules are not migrated. This is the owner's 01:19 decision.
Opening one in the new loader gives a clear unsupported-legacy-format result:
"This Saved Rule uses legacy v2. NFC cannot migrate it. Recreate and save it
in the new Saved Rule format." The file remains untouched. No v1-to-v2 path,
legacy import command, inferred parent conversion, or partial execution is
part of this design.

The new family's later versions use the adjacent migration chain. Its
implementation must commit a literal schema-version 1 compatibility sample,
with expected resolved ids, typed settings, mappings, initializer, and save/open
behavior. The fixture must be a complete valid new-format document, not
generated from the current serializer during the test.

Every later schema change must load the unchanged sample through the public
loader and all intervening migrations. Assert its resolved meaning, not just
parse success. Add separate cases for renamed ids, deprecation without a
replacement, unknown ids, changed H3 notices, and legacy v2 rejection. Keep
the original sample and expectations when adding newer samples.

## Loading and partial recomputation

### Build and start-up

Extend ADR 0077's build-time generation. Compile built-in IC units using the
canonical compiler, then package their source inventory, H1/H2 records, H3
keys, and deterministic body with H4. Record H5 in build metadata.
Custom content and user Saved Rules never enter the built-in artifact.

Compiled units here mean reusable definition units. They are not executed
plans with selected firmware bytes or per-run authoring state. The accepted
serialization and reconstruction boundary must be resolved before code.
ADR 0077 currently rejects persisting normalized/compiled objects, and
[SPEC.md](../../SPEC.md), section 15.5, limits semantic forms. This proposal
does not silently waive those constraints.

Before publishing built-in units at start-up, check:

- A bounded regular-file snapshot and safe bundle path.
- The supported bundle version, strict header shape, bounds, and body layout.
- H4 body length and digest.
- The closed source/unit inventory and H1/H2 records. Recompute H3 values from
  the carried lock records and the supported loader semantic version.
- H5 computed from the carried lock bytes against the header and the built-in
  source-set identity recorded by the build.
- The resolved build binding for compiled body bytes and invariant-preserving
  reconstruction.

The last item is a required design gate. H4 copied into a modifiable header
is only a corruption check. H5 over lock bytes does not prove that arbitrary
compiled objects correspond to those sources.

An accepted built-in bundle needs no start-up YAML parsing. Switching among
its units uses the accepted immutable definitions. A custom cache must check
custom source snapshots at start-up and before using a newly selected IC.
Built-in H5 never admits a custom cache.

### Custom source changes

Watch only the custom folder. Recheck actual bytes at start-up, IC selection,
and before accepting a run. Watching is a notification mechanism, not proof
that no change occurred. Work from bounded immutable file snapshots.

The reload use case must:

1. Snapshot changed, added, or removed custom sources and compute observed H1.
2. Resolve their ids and candidate references. Update candidate H2 without
   losing the last good graph.
3. Find affected IC roots through both the old and candidate reverse graphs.
   This includes shared definitions, changed references, deleted sources,
   tool declarations, and overrides.
4. Compute affected H3 values and compile only units whose closure or semantic
   version changed. A loader semantic change can affect all custom units.
5. Validate the affected candidate as one coherent generation. Reuse unaffected
   immutable units without rebuilding them.
6. Publish atomically only after validation succeeds. Show "Reloaded custom IC
   files" with the affected ids. Preserve run provenance from older generations.

On a bad candidate, retain the complete last good generation and report the
file, id, and validation failure. Do not mix a new shared definition with old
dependent units. If no valid custom generation exists, block the affected
custom action with a clear error. Keep the independently admitted built-in
source available for explicit selection.

An already accepted run retains its immutable compiled plan and inputs.
Source changes invalidate new admission as required by the shared session
owner. They do not modify an in-progress plan. Publication policy for
independent custom roots during one failed multi-file edit is an open question.

## Required implementation evidence

This proposal adds no tests. Acceptance of later implementation requires:

- Independent byte vectors for H1/H3/H4/H5/H6 and deterministic formatting.
  Cover byte changes, paths, closure order, loader semantic changes, stale lock
  data, malformed headers, and changed body plus header together.
- Built-in bundle/source equivalence through the canonical compiler.
  Verify build provenance separately from corruption detection.
- Custom reload cases for one IC, one shared definition, and invalid content.
  Assert the exact recomputed set and last good retention in each case.
  Include added/removed references and source deletion.
- Override cases for one valid typed field with expected output, an unknown id,
  wrong type, changed H6, conflicting changes, and complete report details.
- The frozen new-format v1 Saved Rule sample, full migration-chain coverage,
  alias/deprecation errors, content-change notices, and legacy v2 rejection.
- Fingerprint migration checks for resolved maps, capability-bound and unbound
  compositions, both bank parents, and postbuild proof/write-authority mismatch.
- Complete output comparisons against unchanged approved Golden expectations.
  Report input-only evidence separately. Rebinding a capability fingerprint is
  not authority to replace an expected firmware hash.

Measure current 1.3.0 and the candidate on the same machine for cold start,
warm start, and IC switching across all ICs. Measure one-IC and shared-definition
partial recomputation against full rebuild and current loading. Report repeated
measurements, affected unit counts, memory, and the source revisions.
The goal is no regression against current loading. Automated timing thresholds
must scale with machine speed, using a calibration or size ratio. Do not add an
absolute millisecond timing assertion.

ADR 0077's approximately 2.2-second start-up figures describe dated 1.1.12
evidence, not a fresh 1.3.0 baseline. Its attribution points primarily to
schema admission and parsing. See
[ADR 0077, Context and Measurement plan](0077-prebuilt-profile-catalog.md).
This ADR supplies no new measurements and makes no loading-speed claim.

## Open questions

1. **Compiled-unit wire format and reconstruction.** What exact definition
   unit can be serialized without creating a second semantic model or bypassing
   constructor invariants? Recommended default: a versioned, language-neutral
   representation reconstructed only through existing canonical validation and
   construction owners. Keep admitted-document packing until equivalence and
   the semantic-form amendment are accepted. Do not serialize arbitrary .NET
   object graphs or per-run plans.
2. **Build binding and damaged built-in bundles.** How are compiled body bytes
   bound to the reviewed build, and what replaces ADR 0077's JSON fallback?
   Recommended default: record expected H4 alongside H5 in build-owned metadata
   under a versioned acceptance contract. Validate critical header inventory
   against the bound body/lock. Resolve generation order without a
   self-referential assembly input. Retain a valid in-process generation on failure.
   With no valid built-in bundle at cold start, block affected built-in actions
   with a repair diagnostic. Do not recompile edited installation sources or
   substitute custom content. The release owner must accept the recovery
   change before the old fallback is removed.
3. **Canonical encoding and format identification.** Freeze H3 framing,
   path comparison, source-root identity, bundle/header versioning, and the
   loader semantic version policy. Recommended default: a domain-tagged
   canonical UTF-8 envelope with ordinal forward-slash relative paths, explicit
   path/hash records, and the loader semantic version. Reject path case
   collisions. Use integer schema-version values starting at 1. For the new
   Saved Rule, retain JSON and add format "nfc.saved-rule" plus schema-version 1
   so neither legacy version can be mistaken for it. The concrete format and
   semantic-version values need approval and fixed vectors. Use YAML for IC
   sources and overrides so the same formatting and H1 rules apply.
4. **Custom selection and override conflicts.** Can a custom declaration share
   a built-in id, and how are several overrides combined? Recommended default:
   select an explicit built-in/custom origin, never shadow by search order,
   and reject duplicate definitions or multiple writes to the same typed field.
   Do not infer ordering from filenames.
5. **H6 base review and reload publication.** Which explicit user action
   accepts a changed override base, and is last good retention per folder or
   per independent IC root? Recommended default: present old/new base and
   effective-value differences, then require deliberate confirmation before
   the tool replaces H6. Publish one coherent custom-folder generation.
   A failed candidate retains the previous generation. Ordinary fmt/check
   cannot confirm a changed base.
6. **New Saved Rule publication identity.** Which new-format semantic fields
   define an immutable published revision? Recommended default: preserve a
   canonical semantic rule digest and exact run provenance under the existing
   Application lifecycle owner. Keep the saved H3 observation outside the
   semantic revision digest, since it is only a notice. Stable-id lookup and
   alias resolution must not carry approval or evidence onto changed content.
   Define this projection before replacing the legacy v2 hasher.

## Consequences

Stable ids survive source edits. Generated hashes detect byte changes without
turning those changes into new names. One dependency graph supports focused
custom reload. The frozen Saved Rule sample makes compatibility a permanent
test obligation.

Raw-byte hashing makes formatting and comment edits invalidate affected caches.
Shared files can invalidate several IC units. Migrations and retained id
records need long-term maintenance. A custom source or workaround produces
clearly marked output without built-in Golden claims.

The proposed compiled bundle changes a durable trust and representation
boundary. It needs explicit acceptance, independent review, equivalence
evidence, and all affected authority gates. These include firmware and release
owners for source admission, and the governance owner for synchronization or
verifier authority changes. No current code,
schema, profile, test, support state, or executable policy changes in this ADR
patch.

## Effects on earlier decisions

These effects become active only after acceptance and the corresponding
contract implementation. Earlier ADRs keep their current status in this patch.
Add reciprocal links when the amendments are accepted, as required by
[the ADR lifecycle](README.md).

| ADR | Proposed amendment or retained authority |
| --- | --- |
| [ADR 0015: Canonical firmware maps and compiled composition](0015-canonical-firmware-map-and-compiled-composition.md) | Amend JSON family/profile/trust-index source binding for the new IC format and replace legacy Saved Rule parent-hash lookup. Retain pure Domain semantics, Profiles compilation, immutable inputs, named address spaces, and one executor. Synchronize SPEC and affected contracts at acceptance. |
| [ADR 0017: Map-bound fact aliases](0017-map-bound-fact-aliases.md) | Unchanged. Name aliases introduced here do not replace evidence-bearing firmware fact aliases. |
| [ADR 0046: Capability and compilation fingerprints](0046-capability-and-compilation-fingerprint-boundary.md) | Amend source-identity inputs and affected wire versions to use H3-based definitions. Retain definition/per-run separation, postbuild proof comparison, and exact admission. |
| [ADR 0049: Unified preload lifecycle](0049-unified-preload-lifecycle.md) | Retain the shared lifecycle. Extend its implementation through the proposed custom reload use case. No independent loader or UI publication authority. |
| [ADR 0068: Derived-file synchronization](0068-derived-file-synchronization.md) | Extend the single-writer contract with IC formatting/lock generation and its check mode. Keep existing artifact-stage generators and protected evidence outside automatic expectation rewriting. |
| [ADR 0075: Bounded catalog preload](0075-bounded-catalog-bundle-preload.md) | Retain bounds and publication discipline. A new bundle representation does not waive resource limits or measurement. |
| [ADR 0077: Prebuilt profile catalog](0077-prebuilt-profile-catalog.md) | Extend admitted-document delivery toward build-compiled IC units, H1-H5 records, and separate custom caches. Amend its raw-document-only representation and fallback only after the open design gates close. Custom data remains outside the built-in artifact. |
| [ADR 0080: Governance reset](0080-governance-reset.md) | Unchanged. Source-format replacement, trust admission, firmware behavior, and release changes retain their classified authority and exact-source evidence gates. |

The new Saved Rule contract will replace the legacy v2 wire format and its
parent-binding compatibility policy. The corresponding owners are
[saved-composition-rule-v2.md](../contracts/saved-composition-rule-v2.md),
[saved-rule-promotion.md](../architecture/saved-rule-promotion.md), and
[SPEC.md](../../SPEC.md). They remain current until the new contract is accepted
and delivered. No earlier ADR is wholly superseded by this proposal.
