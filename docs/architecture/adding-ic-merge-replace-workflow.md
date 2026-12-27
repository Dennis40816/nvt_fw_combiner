# Adding an IC Merge / Replace Workflow

Status: architecture runbook.

This runbook lists the files and review flow for adding one IC to Merge and Replace. It is not a support claim by itself. An IC/mode is releasable only after profile validation, processor diff review, golden regression, and firmware-owner sign-off.

The build embeds the `profiles/ic-files/` tree and its [receipt](../adr/0088-embedded-ic-file-receipt.md).
`IcBuiltInFirmwareSource` passes the verified files to `IcFileTreeLoader`.
`IcRuleCompiler` compiles the selected rule into the shared execution plan.
The [capability policy](../contracts/canonical-capability-policy-v1.json) controls support separately.

## Non-negotiable model rules

- Merge starts from a blank output image; Replace clones an immutable reference/base image.
- UI, CLI, and workbench paths must call the same composition profile/compiler/runner contracts.
- All ranges are half-open `[start, end)` and name their address space.
- Built-in Initial Code, DP, TP, LDC, TPA, and TPB inputs use address-bearing
  source views. TPA is same-coordinate; TPB uses a resolved bank placement
  delta. Compact CtrlRAM payloads alone currently use source byte `0` as the
  normal origin for a nonzero firmware target.
- Section inputs require source-view coverage and may be supplied by a
  compatible same-IC FlashCode. Replace Reference and complete DP AB seeds
  instead require one exact declared container variant.
- Physical IC facts and workflow semantics live in their admitted IC declarations.
  Shared projected family metadata remains read-only. Do not put firmware facts in
  XAML, ViewModels, CLI routing, Bootstrap joins, or one-off scripts.
- Experience selects authoring policy only. It must not create a second byte-execution branch.
- `unknown` integrity behavior is not `none`; it cannot be promoted as supported behavior.
- External tools may mutate only host-created staging copies, then the host must verify changed bytes against declared write ranges.
- Real firmware BIN files stay out of Git unless the owner explicitly approves a golden fixture under `testdata/golden/`.

## Required evidence before coding

Collect these items before adding a production IC profile:

| Evidence | Required for | Notes |
| --- | --- | --- |
| Owner-approved memory map or flash-map source | all workflows | Record source file, sheet/section, revision, owner, and hash when available. |
| Merge source ranges and output size | Standard Merge | Normalize inclusive legacy ranges into half-open `[start, end)`; record every source/metadata/validation read and expected outer length separately. |
| Replace base/reference length and mutable regions | CtrlRAM Replace | Replace never writes back to the input/base artifact. |
| Protected ranges | CtrlRAM Replace | Header, customer info, TP CRC/header areas, and any no-touch regions must be explicit. |
| Combiner postbuild command source | CtrlRAM Replace | Review owner-approved private postbuild and memory-map evidence. Record its ID and SHA-256 in the [public confidential reference manifest](../references/confidential-references.json). |
| FWConfig layout/version reference | postbuild category selection and UI traceability | Record Common FW version, FW/bar, and PID offsets from reviewed evidence identified as `common-fw-configuration-source` in the public manifest. Keep source bytes in the private asset repository. |
| External tool identity | any processor stage | Exact version string, manifest id, executable hash, timeout, and argv shape. |
| Golden fixtures or private golden manifest | promotion | Include input sizes/hashes, expected output hash, source provenance, and owner approval. |

## Owner reference intake

When the owner supplies a mixed folder of IC evidence, run the intake script before changing profiles or C# code:

```text
python scripts/intake_ic_reference.py --source <owner-drop-folder> --ic NT51950 --mode ctrlram-replace --case single --owner <owner-or-team> --source-ref <archive-or-ticket>
```

Use `--mode standard-merge`, `--mode ctrlram-replace`, or `--mode reference-only`. Use `--case` for branch-specific evidence such as `single`, `cascade`, `2chip`, `3chip`, or `dp-0x40000`.

The script stages files under `testdata/golden/owner-handoff/<mode>/<ic>/.../intake/<run-id>/` and writes:

- `handoff_manifest.json` with file sizes, SHA-256 hashes, category guesses, payload role hints, and proposed tracked destinations.
- `NEXT_STEPS.md` with missing document families and promotion checklist.
- `AI_PROMPT.md` with a constrained follow-up prompt for turning the evidence into a reviewed implementation change.

This intake step does not promote support, does not edit C# code, and does not copy private BIN/tool payloads into tracked golden or external-tool locations. Promotion still requires the normal reviewed changes listed below.

## Future Automated Intake Rule

Use `python scripts/create_candidate_ic_intake.py --help` for the concrete
manifest-directed candidate interface. It binds only owner-selected files below
one source root and writes candidate-only JSON records to an existing empty
staging directory. It is deliberately separate from `intake_ic_reference.py`:
the latter is an owner-folder handoff classifier, while candidate intake never
scans a folder and cannot alter runtime registration or existing workflows.

The owner drop folder should contain as many of these as apply:

- flash-map workbook/export and flash header reference;
- `mmap.h` or equivalent memory-map header;
- postbuild BAT/CMD/script/log when TP/CtrlRAM/CRC/header processing is involved;
- FWConfig source or layout note when postbuild category depends on Common FW version;
- combiner source/reference code or exact external combiner tool identity;
- golden input/output BIN files or private fixture hashes for the workflow;
- notes identifying source archive, revision, owner, IC-number branch, expected output filename, and approval status.

For the detailed owner checklist, sentinel BIN validation method, and 0.7.0 refactor gates, also see
[`0.7.0-refactor-and-evidence-plan.md`](0.7.0-refactor-and-evidence-plan.md). That document is a retained historical checklist for NT51926/NT51930 versioned postbuild categories and for universal special-value BIN validation. Active version allocation and completion status are maintained only in [`NFC Roadmap`](nfc_roadmap.md).

## Files to update

Update only the rows that are relevant to the new IC/mode.

| Area | File | What changes |
| --- | --- | --- |
| IC support / exposure policy | `docs/contracts/canonical-capability-policy-v1.{json,md,schema.json}` | IC source admission does not itself expose or promote support. Add or revise an exact route only in its separately approved policy ticket; every authoring/publication/evidence decision must pin the canonical route and capability fingerprint. |
| IC family/map/rule facts | `profiles/ic-targets/`: one `<family>.target.yaml`, its compat file and one pin file per IC | Declare reviewed capacities, named ranges, operations and access rules once, in the target file, and list a new family in `built-families` of `shared.compat.yaml`. The build writes the IC files, rules, route catalogs, projection definitions and tool runs from it; they have no copy under `profiles/ic-files`. The shared Standard Merge and Customized Merge rules, the structure definitions, the tool files and the customization and vendor catalogs stay hand-written under `profiles/ic-files`. Runtime and display consume the admitted projection and compiled plan; do not add a companion C# fact catalog. `python scripts/check_ic_files.py` checks the built documents. An intended data change moves the tree digest pinned in `tests/scripts/test_ic_build_receipt.py`. |
| Built-in publication and deployment | `profiles/ic-targets/`, the hand-written catalogs in `profiles/ic-files/catalog/`, the IC lock and embedded receipt | Add exact route/selection declarations in the target file; the build writes the route catalogs, locks the built documents and embeds them with the receipt. No V2 bundle, registry, trust index, prebuilt pack or materializer is admitted. Existing-vocabulary onboarding requires no IC-specific host routing branch. |
| Replace rule | The same IC declarations and exact `ctrlram-replace` publication | Bind reviewed processor and runtime-reference authority through the existing IC compiler. Synthetic fixtures stay test-only and cannot become a production fallback. |
| Compiler rules | `src/NvtFwCombiner.Profiles/IcFiles/` and shared `Composition/` owners | Extend the existing semantic owner only for a general validation gap, without an IC-specific compiler branch. |
| TP/DP/CtrlRAM compatibility catalog | `flash-maps` built from `profiles/ic-targets/` by `scripts/ic_targets.py` plus `BuiltInTpFlashMapCatalog` | Add reviewed TP/full-Flash shapes and TP Overview rows through member layouts and region references. Canonical CtrlRAM eligibility is physical `owner = tp` plus `kind = ctrlram`; do not add a parallel C# or tag authority. |
| TP Header metadata and behavior | Versioned family/profile contracts | Declare the common `tp-flash-header` definition once, then reference exact resolved spans, fields, series, or groups from read-only or execution behavior bindings. Do not add a parallel C# layout or report catalog. |
| FWConfig metadata reader/catalog | `src/NvtFwCombiner.Application/FlashMaps/FirmwareConfigLayout.cs`, `FirmwareConfigMetadataReader.cs`, and the embedded IC layouts | Use the layout's primary FWConfig address for TP Overview, evidence and declared version write routes. Runtime FWConfig metadata must come from the unique NVT Backup at terminal `T - 0xFFF`; record it in `docs/references/nvt-fwconfig-copy-validation.md` and cross-check exposed primary/Backup fields in golden tests. Do not add a primary fallback. Change layout offsets only through the reviewed layout catalog. |
| Output naming metadata | Versioned family/profile metadata bindings plus `src/NvtFwCombiner.Application/Composition/CompositionOutputNamingExperience.cs` | Add DPCMI and FWConfig typed fields, target purposes, and FlashCode naming metadata only from owner-approved evidence. UI passes selected slot roles and paths; it must not decide DP/TP version offsets, CMI branches, metadata priority, or date/name format. |
| CtrlRAM postbuild catalog | [`disclosure-postbuild.document-json`](../../profiles/ic-targets/documents/nt51950-diffdlm-policies.json), named by `profiles/ic-targets/nt51950.compat.yaml` | Add structured command sequences, branch rules, staged-file names, firmware block ranges, evidence source, and Common FW rule metadata. Update the pinned SHA-256 and parity tests; never assemble one shell command string. |
| External tool manifest | `external-tools/legacy-combiner/.../manifest.json` | Add or update only when a new exact `combiner.exe` binding/version is approved. |
| Golden manifest | `testdata/golden/canonical/manifest.json` | Add owner-approved direct cases or explicit fact-scoped aliases only. Keep diagnostics outside canonical expected evidence. |
| Golden test disposition | canonical case `provenance/case.json` | Declare one typed disposition and exact test-symbol evidence; allowed differences require named, bounded `output-image` half-open ranges. |
| Architecture docs | `docs/architecture/supported-ic-matrix.md` and `docs/architecture/ic-workflow-flowcharts.md` | Add the IC/mode status, support gaps, flow id, and evidence notes in the same PR. |
| Processor docs | `docs/architecture/ctrlram-replace-status-report.md`, `docs/architecture/ctrlram-postbuild-command-matrix.md`, and `docs/architecture/integrity-processing-matrix.md` | Update when command count, CRC/header behavior, allowed writes, processor status, experiment result, or owner conclusion changes. |
| Tests | files under `tests/` listed below | Add contract, catalog, postbuild, CLI/UI, and golden coverage matching the risk. |

Do not add IC-specific byte behavior to:

- `src/NvtFwCombiner.Presentation.Avalonia/**`
- `src/NvtFwCombiner.Cli/**`
- `src/NvtFwCombiner.Cli/CliApplication*`
- focused Bootstrap port adapters, unless the change is only adapting compiled profile data into an existing typed request.

## Standard Merge steps

The build generates every family listed under `built-families` in
`profiles/ic-targets/shared.compat.yaml`. Edit the sources in `profiles/ic-targets/`.

1. Normalize source evidence into output capacity, fill byte, address spaces, and copy ranges.
2. Under `profiles/ic-files/definitions/`, reuse shared metadata definitions. Add only missing facts.
3. Reuse a plan in `profiles/ic-files/rules/standard-merge.yaml` or add
   `rules/standard-merge.<ic>.yaml` for a new rule. Declare the inputs, initialization, ordered
   steps and output naming.
4. Declare the IC ID, sizes, topology, layouts, metadata and disclosure in the family's
   `<family>.target.yaml` and its compat file. Add one pin file per IC and list a new family in
   `built-families`.
5. For an IC with no frozen V2 data, add its ID to `ICS_WITHOUT_V2` in
   `scripts/ic_files_metadata_envelopes.py` and `IcsWithoutV2.Ids` in
   `tests/NvtFwCombiner.Bootstrap.Tests/IcsWithoutV2.cs`.
   The checker admits only Standard Merge for these ICs.
6. Declare each approved `standard-merge` route in the target and compat files. The build writes
   the route catalogs. Each route needs its plan fingerprint in the pin file, and no script
   produces it for a new IC. Compile the route's plan and take
   `CompiledComposition.FingerprintRulePlan` of it, as
   `tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcPublishedPlanBindingTests.Overlay.cs` does. With
   an empty value the capability catalog does not load. Update `catalog/customizations.yaml` and
   `catalog/vendor-options.yaml` when applicable.
7. After a hand-written file under `profiles/ic-files` changes, refresh `ic-files.lock.yaml` with
   `python scripts/ic_files.py fmt --root profiles/ic-files`. Check receipt generation with
   `python eng/ic-tree/build_receipt.py --root profiles/ic-files --check`.
8. Add the matching route to `docs/contracts/canonical-capability-policy-v1.json`.
   Match `routeId`, `icId`, `workflowId`, `icCountVariant` and `mapVariant`.
   Pin the route's capability fingerprint in its decisions and the Golden manifest's
   `routeEvidence` row. Refresh the reviewed policy pins with
   `python scripts/sync_derived.py --only reviewed-source-pins --write`.
9. Run `python scripts/check_ic_files.py` to check the declarations and routes.
   Test blank initialization, copy order and invalid lengths for each input.
10. Add approved Golden fixtures under `testdata/golden/canonical/`.
    If the firmware must stay private, record the private Golden manifest and sign-off.
11. Update `supported-ic-matrix.md` and `ic-workflow-flowcharts.md`.

Minimum tests:

- IC file loading, rule compilation and route selection tests for the changed layouts
- `tests/scripts/test_ic_files_without_v2.py` for ICs without a V2 baseline
- `tests/scripts/test_ic_targets_standard_merge.py` for the Standard Merge plans
- canonical capability policy schema/loader tests and exact-route projection tests when support exposure or family facts change
- `tests/NvtFwCombiner.GoldenRegression.Tests/StandardMergeWorkbenchGoldenTests.cs` for complete output comparisons
- CLI/UI smoke tests only when the new IC changes surfaced selector behavior or output naming.

## CtrlRAM Replace steps

1. Add or confirm TP/full-Flash shapes and TP flash-map CtrlRAM rows in the target file whose `ics` list names the IC. `nt51927.target.yaml` also serves NT51917 and NT51928, and `nt51929.target.yaml` also serves NT51919 and NT51932. `flash-maps` is built from those `map` rows. For NT51950 and NT51951 it is written by hand, in `flash-maps` of `nt51950.compat.yaml`.
2. Add or reference the canonical TP Header definition and declare exact behavior bindings for header copy, backup, CRC, processor, or report consumers. When the same-IC Standard profile declares report classification, every admitted CtrlRAM runtime registration names that exact map through `reportMetadataMapId`; when it declares none, the field is absent. Do not infer the map from capacity or input length, and do not add a parallel geometry or report authority.
3. Use owner-approved postbuild/mmap evidence to update [`disclosure-postbuild.document-json`](../../profiles/ic-targets/documents/nt51950-diffdlm-policies.json) and refresh `source-content-hash.disclosure-postbuild` in `profiles/ic-targets/pins/nt51950.yaml` (SHA-256 of the UTF-8 JSON).
4. Declare only owner-provided runtime postbuild revisions. One runtime profile covers Common FW
   `[1.0.0, infinity)`; multiple profiles form ordered effective-version intervals whose next entry
   starts the next range. Evidence-only entries create no runtime boundary. Test interval edges and
   fail closed only when multiple runtime profiles cannot be selected unambiguously.
5. Declare build plans from distinct owner-provided command sequences. Use `single` and generic
   `cascade` (`Number > 1`) unless command evidence requires exact 2/3-chip or non-overlapping count
   ranges. Never create a plan from a golden's observed count.
6. Ensure selected staged-file blocks map to visible CtrlRAM rows.
7. Ensure every CtrlRAM Replace run executes the required postbuild sequence. A raw range replacement without postbuild is not a finished image.
8. Confirm processor allowed write ranges include every Combiner-written byte and reject all others.
9. Run self-replacement and idempotence tests against postbuild-canonical output, then compare with owner golden output when available.

Minimum tests:

- `tests/NvtFwCombiner.Infrastructure.Tests/ExternalTools/BuiltInPostbuildProfileCatalogTests.cs`
- the existing Application postbuild planner/command parity tests
- `tests/NvtFwCombiner.Infrastructure.Tests/FlashMaps/BuiltInTpFlashMapCatalogLoaderTests.cs` plus the Bootstrap flash-map projection tests
- processor/staging tests for command argv, staged-file seed bytes, changed-range verification, and failure cases
- UI smoke or CLI tests proving Preview/Build records the postbuild sequence and final artifact hash
- private CtrlRAM golden regression before support promotion

## Documentation update rule

Every IC workflow change must update:

- `docs/architecture/supported-ic-matrix.md`
- `docs/architecture/ic-workflow-flowcharts.md`

Also update these when applicable:

- `docs/architecture/ctrlram-postbuild-command-matrix.md` for CtrlRAM command count, branch, or alias changes.
- `docs/architecture/integrity-processing-matrix.md` for CRC/header, processor, allowed read/write, or evidence changes.
- `docs/architecture/nt51950-nt51951-dp-length-policy.md` for NT51950/NT51951 DP Perspective behavior.

## Verification commands

Run the narrowest meaningful tests first, then the repository gate before completion:

```text
dotnet test tests/NvtFwCombiner.ProfileContract.Tests/NvtFwCombiner.ProfileContract.Tests.csproj --configuration Release --no-restore
dotnet test tests/NvtFwCombiner.Application.Tests/NvtFwCombiner.Application.Tests.csproj --configuration Release --no-restore
dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --configuration Release --no-restore
dotnet test tests/NvtFwCombiner.GoldenRegression.Tests/NvtFwCombiner.GoldenRegression.Tests.csproj --configuration Release --no-restore
python scripts/verify.py --all
```

For CtrlRAM/postbuild changes, also run the hash-pinned catalog, planner/argv, staging processor diff validation, and UI/CLI Preview/Build report tests.

## PR notes checklist

Every PR that adds an IC workflow must state:

- IC, mode, composition kind, experience, IC-number choices, and address spaces.
- Evidence sources, hashes, owner, and confidentiality class.
- Changed firmware facts: ranges, operation order, initialization, padding/truncation, processors, allowed writes, output naming.
- Golden evidence run publicly or private evidence that remains owner-gated.
- Commands run and any residual evidence gaps.
- Risk class. Memory ranges, postbuild command order, processor write ranges, and golden output promotion are R3 and need firmware-owner review.
