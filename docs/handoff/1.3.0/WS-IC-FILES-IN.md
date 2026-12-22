# IC file import: local admission and evidence

## Current state (checker follow-up of PR 753, 2026-11-30)

- Base: trunk `1.3.0` at `94ceaf696`. The delivery holds the IC data of the
  rule comparison work, the corrections below and the bank region instances.
  No C#, loader switch or built-in JSON is changed.
- Bank region instances: the banks of NT51950 and NT51951 that relocate B name
  `a-tp-placement` and `b-tp-placement`, the owners that the built-in family
  maps use. The relocation transform of the NT51950 and NT51951 AB Merge plans
  names both instances as its addend source, and every AB Merge plan requires an
  addend source. The addend values are unchanged. A bank without
  `region-instance` is named by its own `id`. The checker resolves both names,
  requires the bank start difference to equal the addend, and compares the complete
  instance identity/start dictionary with every bound built-in map, including a
  map that takes its region set from a fact alias. A map without instances needs a
  layout without banks. Removing or adding a bank, instance or start is refused.
- The IC files do not carry `nt51926-ctrlram-replace-fw141-cascade`. The package
  trust index never registers this profile, so no product run can select it
  (decision 269, R61 evaluation). Its two bindings and the General Replace binding
  that used its tool invocation matched the same conditions as the
  `fw141-runtime-cascade` bindings. The three bindings, their three layouts, plan,
  naming, invocation and the facts that only they used are gone. The built-in
  profile, the tests and the Golden case that use it as a reference are unchanged.
- `ic/nt51917.yaml` and `ic/nt51927.yaml` no longer bind the Standard Merge profile
  of the other IC. The package trust index registers each of the two profiles for
  one IC. Both bindings of one file matched the same facts and their layouts differ
  in the metadata fields, so a selection could not be unique. Each file loses one
  binding and its layout. The selection lists lose six entries, and the NT51927
  footer row points to the registered binding. The naming template references stay.
- Only `nt51926-ctrlram-replace-fw141-cascade` declares `stagedSourceBindings`, so the `staged-sources`
  property is gone too. The checker refuses a bound or reused built-in stage
  that requires staged sources, with the same diagnostic on both paths.
- The checker refuses a binding or a naming reference that uses a built-in profile
  without a registration in the package trust index. ADR 0072's 2026-09-21
  decision disables the Desay specialization and retains its closed definitions
  for future explicit readmission. A pinned list retains `nt51950-ab-merge-desay`
  and `nt51951-ab-merge-desay` for authoring comparison only; this is not runtime
  availability. Registered binding profiles must match the registration IC, and retained
  definitions must match the IC applicability of their profile-bound family maps.
  Naming references reuse templates and do not select a profile; their existing
  unregistered-profile refusal remains. Every `sourceIdentities` name must occur
  in the authoring documents or their aliases; 73 unused names were removed.
- The NT51926 DP single candidate of General Replace admits its DP region only,
  as ADR 0020 and the built-in access rules state. The checker compares the
  nonempty mappings, output root, admitted regions, region space/range and naming
  template/lock for profiles whose `experience.experienceId` is `general-replace`.
  Profile selection first matches the IC rule binding's `id` prefix before `@`
  to the built-in `profileId`; it does not match the referenced rule ID, plan ID,
  layout ID, IC name or invocation ID. The other General
  Replace bindings have no such profile and keep their earlier declaration.
- Owner search/disposition: `reuse` the postbuild catalog and its DiffDLM policies,
  built-in profile stages/views and version-bound family maps; `extend-owner`
  `check_ic_files.py` and its pytest. AB arguments exist only in
  `ExternalCombinerInvocationCatalog.cs`; the small
  `scripts/ic_files_ab_invocations.json` pins them with that provenance,
  and pytest compares the complete argument contracts with the C# source text.
- Inventory: nine IC files (eleven IC identities), 60 YAML documents, 167 layouts,
  170 rule/layout pairs, 169 fact sets, 94 canonical routes, 38 expected IDs,
  132 inventory rows and 18 shared tool parameters. There are 52 invocations
  (51 legacy, one footer) and 168 command instances. Cascade pins are
  **58 command IDs / 94 instances / 43 NF blocks / 41 layouts**.
- Each legacy invocation must match one complete ordered catalog command list
  for its declared processor owner, including family, mode and CRC. Every block
  is compared for complete source/target geometry and order. Only the catalog's
  active-record DiffDLM expansion is normalized. No block reference may hide an
  offset/length. Every block endpoint uses its referenced region's address space;
  NF follows the existing normal/VN/Diff convention through 25 explicit
  `output-image` operation slices, with unchanged expanded ranges.
- Bindings whose `id` prefix before `@` equals a built-in `profileId` compare
  complete non-footer stage sets (82 bindings / 100 pairs). Stage ranges also
  cover reused same-ID stages in local, bank and General layouts: 51 distinct
  invocations / 31 stage IDs. These counts are emitted by the checker and tied
  to this paragraph by `test_stage_coverage_counts_match_current_document`.
  Read/write comparisons
  use version-bound built-in map geometry, with cascade payload writes narrowed
  by declared IC Count and Backup checked separately against the catalog policy.
  The 48 bindings without a same-ID profile still lack full binding equivalence;
  reused stage checks do not turn them into complete profile comparisons.
- Removed 67 unused `diffdlm-input` layout selections and 17 unused `reference`
  selections, plus 26 selections of two unused `dp-input` records without sizes
  lists: six backing input records and three now-unselected fact sets.
  Fifteen live fact sets formerly named `pre-diff-check` retain their used slices
  under `active-diff-write` names. No unused extent/private slice remains.
  Shared records count as used only through a consuming selecting layout;
  unselected fact sets and private records fail validation. At that step all 172
  layout projections retained complete invocation geometry and all 197 resolved route
  selections compare equal after removing only the dead inputs and allowing
  the authorized NT51951 document capacity addition. No DP input sizes changed.
- IC document sizes must equal the set of fixed layout sizes in both directions.
  NT51951 now includes `0x40000`. Any declared input `sizes` list on a same-ID
  built-in exact-capacity route must equal that layout capacity. Absence of a
  list does not assert an exact source envelope; host policy remains required.
- YAML lock SHA-256:
  `2e719313159211b7ccc0ef8aee64f59d4f957cee7bdc3297d703040909287857`.
  This lock covers the 60 YAML sources; the AB reference JSON is independently
  pinned by its C# provenance test.
- Previous-checkpoint verification: formatter and `--check`, both checker modes and the two complete
  pytest modules pass (208 tests). Measured checker times: normal 3.91 s,
  fallback 3.15 s. No executed firmware parity is claimed.
- The crossed Standard Merge bindings that the strict registration comparison
  rejected in `ic/nt51917.yaml` and `ic/nt51927.yaml` are removed, see above.

Known migration limits (loader-switch blockers):

1. `catalog.json` `diffDlmPolicies` and host policy remain the only owners of
   active source length and the uniform record check until the follow-up change
   declares them. The loader switch must not remove either owner before that.
   The separate `nfc-env-dlm` lane owns schema/loader/compiler source envelopes
   and DiffDLM source checks; this delivery does not implement them.
2. NT51950 and NT51951 256K Standard Merge layouts declare exact length only.
   The built-in `sourceEnvelopeBinding` permits nonstandard source length with
   a warning, and is not expressed here yet. The loader switch must not replace
   that behavior before it is declared. The same restriction applies to the
   nonstandard reference base of NT51950 CtrlRAM cascade.
3. The non-Desay `dp-ab-input` of NT51950 and NT51951 declares a minimum length
   only. The built-in slot requires the exact capacity. The loader switch must
   not remove that check before the IC files declare it.
4. The other General Replace plan admits the whole `flash-image`. Region access
   and the processor requirement stay with the host policy. The loader switch
   must not remove either owner before the IC files declare them.

Not compared with a product owner by the checker (schema, reference, usage and
range checks are not full product equivalence):

1. Full binding equivalence for the 48 listed binding IDs whose prefix before
   `@` has no built-in `profileId`; reused stage checks cover only the declared
   stage identity/invocation, staged-source refusal and read/write geometry. Route and
   combination inventories prove declared selections, not support, promotion,
   topology policy, IC Count applicability or evidence certification.
2. Layout/region completeness and geometry outside consumed processor views,
   command blocks, General Replace allowed regions, CtrlRAM targets and bank instance bases;
   region kind, owner, access, alignment, origin and parent semantics; bank
   instance template/shape, bank-processing selection, rebases and finalization.
   Fixed size inventory equality is internal, not independent map equivalence.
3. Input requiredness, kind, cardinality, source/container envelopes, minimum/
   maximum length, short/long policies, normalization and extraction. Exact
   capacity `sizes` are compared only when declared on matched bindings; a
   missing list remains a migration gap, not proof of exact capacity.
4. Metadata fields/locations/decoders, assertions, bits, relations, semantic
   annotations, spans, series/groups, bindings, map selection, formatting and
   missing-value policy. References are checked, not their product meanings.
5. Complete rule operations and their pre/steps/post order, initialization/
   clone, fills, copy/transform geometry, encoding, overlap, conditions and
   settings/defaults. The addend-source delta, catalog command blocks and ten
   General Merge recipe projections are narrower checks. General mapping
   length/protection/overlap policy outside those recipe checks is not compared.
6. Processor target space/view, authority and step overlap; artifact bindings,
   execution ordering/options, integrity/check algorithms, coverage, stored
   locations and recompute policy outside the compared stage/catalog geometry.
   `unknown` remains unknown; the checker establishes neither `none` nor CRC bytes.
7. Invocation tool binding and executable/version/hash policy, artifact semantics,
   footer method-table values/conditions, placement marker/mismatch semantics,
   and staging initialization/extents including `tp-b-work-length`. Catalog
   argv and Backup/NF geometry comparisons do not establish those facts.
8. Naming templates/tokens, decoders and override policy outside the ten General
   Merge filename comparisons and the matched General Replace template/lock
   check; General Merge lock/token policy is not independently compared.
9. CtrlRAM Replace mapping root, length policy and protected-region policy. The
   targets and their access are compared for every CtrlRAM binding that has a
   built-in profile of the same ID.
10. Source provenance, source/conversion hashes, lock freshness, runtime lowering,
   complete output bytes and Golden evidence. Formatting/lock checks belong to
   the formatter; this checker executes no firmware and proves no byte parity.

### 2026-11-30 PR 753 checker follow-up (lane nfc-ici-chk2)

Admission: local R1 checker/test correction on `feature/1.3.0/ici-chk`,
HEAD `7f0996a83298bee38c4bc65b2fdf83ced6008f51`, merging
`a816f8b2e3389b321ff24410888319ef47881718` in file content only. Host owns
index resolution, review, build and integration; no Git write, dotnet, subagent
or nested review is authorized. Mutable surfaces are this log, the checker,
its existing profile comparison module, source identity inventory, script tests
and the requested root report. No YAML, built-in profile or firmware byte changed.

Owner search: `reuse` the package trust index's explicit registration IC and the
retained profiles' version-bound map applicability; `extend-owner` the existing
`ic_files_profile_checks.py` registration comparison and `check_ic_files.py`
identity validation/stage diagnostics. No new type or execution path is needed;
`reject-duplicate` name-derived IC selection and UI/runtime policy copies.
Naming references remain template references, not profile selectors. Retain
the original unregistered-profile refusal for both binding and naming IDs.

The conflict resolution retains complete General Replace and bank comparisons,
removes the obsolete staged range comparison and its six tests, and preserves
the built-in staged-source refusal. Reused-stage failures retain their range
context except that an unsupported staged-source requirement reports exactly
the same refusal as the same-ID path. Stage coverage counts are measured from
consuming layouts and checked against the current document. The source identity
inventory loses exactly 73 names (six newly unused and 67 older unused names).
Negative test regexes identify the specific refusal, and formatter recovery
also compares the complete located diagnostic and retained backup path.

Delivery findings recorded within this lane's authorized document scope:

- `BUG-20261130-ici-chk2-registration-ic` (P2, fixed in this branch): the strict
  registration IC comparison found two crossed Standard Merge bindings.
  `package-trust-index.json` registers each of the two profiles for one IC, and
  `ic/nt51917.yaml` and `ic/nt51927.yaml` each also bound the profile of the
  other IC. Both bindings of one file matched the same facts, and their layouts
  differ in the metadata fields. The crossed binding and its layout are removed
  from each file, with their selection list entries. The naming template reference stays.
- `BUG-20261130-ici-chk2-test-dependency` (P2, open environment): the requested
  `python -m pytest tests/scripts -k ic_files -q` selection cannot finish
  collection because the interpreter lacks `yaml` (30 collection errors).
  Targeted IC modules do not require that dependency. No environment install
  or repository dependency change is part of this correction. Although the
  process temp variables were explicitly set to the owner-specified external
  root, `tempfile.gettempdir()` falls back to the worktree; generated test
  artifacts were removed. Temp-dependent results are not a canonical
  external-test-area pass.

After the data correction the host ran formatter `--check`, both checker modes
and `python -m pytest tests/scripts -k ic_files`. Both checker modes pass. The
test run returned 222 passed and 2 failed. The two failures pinned the old
counts. The data now has 170 rule/layout pairs, 82 stage bindings and 100 stage
pairs, and both cases pass with the new counts.
No firmware execution, Golden, integration readiness or publication is claimed.

### 2026-11-30 checker coverage correction (lane nfc-ici-chk)

Admission: local R1 checker/test correction on `feature/1.3.0/ici-chk` at
`24133f708391f38a9176cb9abca4da2021e87046`; primary writer, host reviews.
`reuse` built-in profile experience/output/views/stages, version-bound family
maps and the postbuild catalog; `extend-owner` the existing checker through
`ic_files_profile_checks.py`. Search covered their declarations, checker callers,
both schema engines, all `.get`/membership skip sites and structural pytest.
No new type, product fact, firmware byte, IC source, schema, rule, part, lock,
built-in profile or runtime behavior changes. The new module keeps the existing
checker below its starting size; the isolated-clone fixture includes it.
Each relocation/bank fault now asserts its own complete deterministic message.
Negative coverage adds missing/empty staged copies, source range drift, empty
General Replace and CtrlRAM mappings, root/lock drift, missing/mis-spaced allowed
regions, and incomplete/changed/extra bank instance sets (including bank-ID
fallback and an aliased region set). The plan kind of every compared binding must
equal the built-in experience, so a plan cannot choose another access check. No
stage with required staged copies has an authorized omission.

On the merge with 1.3.0 (e10cfaad, 591db6ce, 94ceaf69) the host ran both
checker modes, the structure verifier and the three IC pytest files: all pass
(235 cases). The NT51925 CtrlRAM access check of #755 moved to the profile
checks module and now also refuses an empty mapping list, and a missing or empty
allowed-regions list. It compares every CtrlRAM binding: eight single-chip
bindings of NT51926, NT51950 and NT51951 no longer allow `diff-ctrlram`.
Delivery ledger: `BUG-20261130-ici-chk-comparison-skips`.

All checkpoint text below is historical, superseded by this Current state section where it differs.

## Historical state (review corrections, 2026-11-30)

This section supersedes the admission and checkpoint text below where they differ.

- Base of the third correction: `feature/1.3.0/ici-p1` at `18d86ab3bd0a89753149fad5daf40dcff29f5370`; lane `nfc-ici-p3`, retaining the uncommitted p2 patch. Earlier import bases and checkpoints below are historical.
- `scripts/verify.py` is not changed and not an owned path. The two IC file checks run only through
  the repository-script pytest shards. Text below about a verifier registration is superseded.
- `profiles/ic-files/**` is not authoritative yet. `profiles/built-in` stays the only runtime source
  of firmware facts. `scripts/package.ps1` hashes all of `profiles`, including these files, into `embeddedProfileCatalogSha256`; no other runtime loader, discovery or build consumer reads these authoring files. Each IC file starts
  with a comment that it makes no firmware execution or byte-parity claim. The g.1 loader change is
  the migration seam that makes these files authoritative and deletes the old declarations.
- ADR 0085 (IC file identity and hashing) is a Proposed draft outside this repository. It is not in
  `docs/adr` yet.
- Intentional drift gate: `scripts/check_ic_files.py` reads the canonical capability policy, the
  recipes and the built-in General Merge profiles, and pins the route and file counts. A contract
  change that adds a route therefore also needs the matching IC file change in the same pull request.
  It compares the exact 94 canonical route IDs, 38 expected identities and 132 inventory rows; validates each declared selection against the IC binding/layout/plan; and compares ten General Merge recipes with the linked built-in profiles for setting bounds, filename template, logical output/overlap, extent and fill. It also compares non-footer integrity run sets (stage ID, kind and invocation profile ID) for every binding whose ID before `@` equals a built-in `profileId`: 86 bindings / 104 rule-layout pairs. All 49 bindings without a same-ID profile are listed as not compared. Optional vendor footers have a separate footer contract, not a `processorStages` entry. This does not establish full equality of firmware declarations.
- Every IC document's `logical-output` declares `header-crc` as `unknown`, with no claimed write locations. A profile without processor stages does not establish `none`; Standard Merge rejects `kind: none` because no built-in evidence authorizes that treatment.
- Cascade drift gate now checks every catalog command: 58 command IDs, 96
  invocation/command instances, 44 NF blocks and 43 consuming layouts. NF
  membership, staged source geometry, output geometry and complete block order
  must match. Only the documented DiffDLM `diff` to ordered `diff-write-N`
  expansion is normalized. All fifteen formerly missing NF blocks are present.
- Latest local gates: formatter/check, normal and forced-fallback checker, and
  both complete pytest files pass (121 cases). Task-only worktree temp use was
  explicitly authorized after external access was denied; this does not change
  the canonical verifier environment policy. Host review/integration remain pending.

### 2026-11-30 third correction admission (lane nfc-ici-p3)

State: local work authorized on `feature/1.3.0/ici-p1@18d86ab3b`, retaining
the uncommitted p2 patch. Primary writer only; host reviews. No Git writes,
dotnet, runtime changes, built-in JSON changes or DiffDLM workspace edits.
The owner explicitly authorizes the remaining fifteen catalog NF blocks.

Owner search: `reuse` `ctrlram-postbuild-v2/catalog.json` for ordered block
identity, source space/offset/length and target range; `reuse` its `flash-map.json`
for NF memory regions. NT51919 and NT51929 select cascade for counts 2 through 8;
NT51950 selects generic cascade. Their NF maps are always visible and contain
the complete declared target ranges. `LegacyCombinerPostbuildPlanCompiler.Resolve.cs`
selects the cascade commands and expands only the DiffDLM template, preserving
other blocks and their order. `BuiltInTpFlashMapCatalog.Postbuild.cs` filters NF
only from selectable sources, not executable commands. `extend-owner` the
existing checker and pytest; no new semantic type or execution path.

Risk remains R3 by profile path. Scope: the IC source includes, source fact sets,
legacy tool blocks, generated lock, checker/tests and this delivery's records.
Acceptance: add exactly NT51919 x7, NT51929 x7 and NT51950 x1 NF blocks with
catalog geometry/order; reject missing/extra NF in every cascade command;
formatter/check, both checker modes and both pytest files. Host retains C#,
independent review, integration and release evidence gates. External temp access
was denied; the owner's task-only worktree temp exception applies and is cleaned
up at the end. The user-level root is absent in this shell; the inherited process
declaration supplies the existing external root without persistent changes.

## Dispatch and admission

- Outcome: import the owner-delivered structure C sources, formatter and
  structural validation into the repository. No loader binding or support promotion.
- Authority: local Python/data edits only; no commit, push, PR or dotnet execution.
- Base: `c3cc65875`, branch `feature/1.3.0/ic-files-in`, target `1.3.0`.
- Risk: R3 because `profiles/**` retains the output-byte path gate.
- Writer: primary Codex session. No delegated writes.
- Owned paths: `profiles/ic-files/**`, `scripts/ic_files*`,
  `scripts/check_ic_files.py`, `scripts/verify.py`, `tests/scripts/test_ic_files*`,
  `tests/scripts/fixtures/ic-files/**`, and this workstream's evidence/bug records.
- Semantic owner: the delivered structure C schemas and `check_c.py` own
  authoring structure, reference resolution and range validation. The delivered
  `ic_files.py` owns formatting and lock generation. Existing Profiles IC loader
  parts remain unchanged; this task adds no executable firmware path.
- Search evidence: inspected `scripts/verify.py:verify_structure_postchecks`,
  the delivered `check_c.py`, its `c_model.py`/`check_examples.py` dependencies,
  the formatter/config/tests, `profiles/AGENTS.md` and the conversion report.
- Disposition: `reuse` the authored files and formatter; `extend-owner` to make
  the existing structural checker self-contained and register it with the verifier.
- Non-goals: C#, existing profile JSON, firmware bytes, Golden expectations,
  loader integration, hash-policy acceptance, release or publication.
- ADR 0085 is Proposed. Importing an authoring tool does not accept its open
  bundle, runtime identity, override approval or Saved Rule design decisions.
- Narrow gates: formatter pytest; structural checker pytest on the real imported
  tree, including both schema engines and malformed-input rejection.
- Original final local gate: `python scripts/verify.py --structure-only` (historical import scope; the correction uses only the owner-listed Python gates).
- Environment: owner-authorized process-only `.tmp/temp` and explicit pytest
  `--basetemp` under `.tmp`; no persistent environment changes or PYTEST_ADDOPTS.
- Residual integration gates: independent review of the frozen local patch,
  protected CI, exact-head review after any future commit, and firmware-owner
  approval for the final R3 push. No Golden execution is claimed here.

## Checkpoints

### 2026-11-28 import

State: local; uncommitted patch.
Evidence: probe write/delete passed; 65 files / 2,943,736 bytes copied and
compared byte for byte before formatting. A manifest is retained in ignored
local scratch for final source/semantic comparison.
Open: the normal verifier requires an external test-area root, while this
sandbox permits writes only in the worktree. Do not change that guard.
Next: run formatting, port the structural checker and execute the scoped gates.

### 2026-11-28 formatter and clean-clone validation

State: local, verified by the narrow commands below; canonical gate remains blocked.
Evidence:

- First `python scripts/ic_files.py fmt --root profiles/ic-files`: exit 0,
  3.957870 seconds; formatted 60 source documents and created the lock.
- Second command with `--check`: exit 0, 3.763725 seconds, no drift.
- The tree now has 66 files / 2,903,528 bytes. The lock has 60 entries,
  14,445 bytes, SHA-256
  `e6307f7846c58dda0ccfbaa55006173d879fc410447e1c4e3f417e0f15b4f271`.
- The original conversion reader independently compared all 60 source documents
  after formatting: values and list order are unchanged after hexadecimal
  spelling normalization. All five schema files remain byte-identical.
- Initial imported formatter module: 81 passed. Added real-tree lock/check
  coverage and structural/clone/registration tests: combined 90 passed before
  the final nested YAML coverage; final structural module: 10 passed.
- Ruff passed for the imported/new Python tool and test modules.

The port is `scripts/check_ic_files.py`, based on the delivered `check_c.py`.
It retains schemas, semantic IDs, historical alias restrictions, typed tool
parameters, all reference/range/metadata/variant checks, exact 94 canonical
routes and 38 expected identities, ten General Merge baseline comparisons,
and all 22 original negative controls. It reads both `.yaml` and `.yml`
recursively, matching the formatter's source inventory. The formatter's
restricted YAML reader is reused instead of adding another parser.

Only the needed helper functions were carried from `c_model.py`,
`check_examples.py` and `authoring.py`; no `tools-src`, generator or drill tree
was copied. The unchanged route selection inventory is carried as
`scripts/ic_files_routes.json` to retain the route/selection assertions.
`scripts/ic_files_structure_refs.json` carries 858 immutable historical source
IDs, the 38 expected route IDs, existing General Merge profile paths and one
unchanged negative-control context. These inventories are necessary for the
original checks and contain no outside paths.

Conversion-only checks were deliberately not admitted as ongoing validation:
`source_hashes` (historical A source/provenance and external planning-authority
hashes, including the cause of `Authority source drift`) and the full A/C
`equivalence` comparison. Their immutable inputs are not repository sources.
The source report remains dated conversion evidence. No schema, reference,
range, baseline assertion or negative control was removed. No firmware parity
or production support is inferred from this import.

`verify_structure_postchecks` now runs read-only fmt checking and the checker
with its normal and forced-fallback engines. No workflow changed. The exact
`python scripts/verify.py --structure-only` entry point exits 1 before checks:
see `BUG-20261128-ic-files-in-verifier-environment`. Its external test-area
guard remains unchanged. PyYAML is absent and the sandbox blocks installation;
Polytail and the existing sentinel dry run pass independently.

The pre-existing authority-policy test fixes the structure subprocess inventory
at four scripts. A read-only dry run confirms exactly the two new paths are
added, with no old step removed. The existing test is untouched under the
owner's no-expected-value-change instruction; the scoped clarification is
pending. See `BUG-20261128-ic-files-in-structure-step-expectation`.

## Disposition of the six source fmt bug records

The source worktree is read-only. None of its six records is copied as an open
issue: the four product fixes were already in the imported tool and are now
covered by the passing final tests; the other two are resolved for this task
as described below. This table records their updated disposition without
deleting or rewriting the source records.

| Source bug suffix (`BUG-20261128-ic-fmt-`) | Status here | Fix/evidence |
| --- | --- | --- |
| `diagnostic-boundary` | fixed | Invalid escape/float/surrogate inputs return located errors without writes; regression tests pass. |
| `optional-identities` | fixed | Required identity namespaces are explicit; empty optional invocation arrays pass. |
| `recovery-backups` | fixed | Fault-injection tests preserve original recovery bytes and report incomplete rollback. |
| `unicode-idempotence` | fixed | Unicode separators stay escaped; second fmt and check pass. |
| `draft-authority-drift` | fixed for the repository checker | External historical provenance/authority reads are absent; isolated clone passes. |
| `test-temp-fallback` | fixed for this task | Explicit owner-authorized `.tmp/temp` and `--basetemp` permit tests; no implicit fallback. The separate canonical verifier environment blocker remains open above. |

### 2026-11-28 independent frozen-patch review

State: locally reviewed; not integrated or published. No commit.
Reviewer: separate fresh Codex reviewer session `/root/ic_files_review`, without
the author's conversation; inherited model identifier not exposed, role effort
`high`. Author: primary Codex session `/root`; configured model identifier not
exposed. No model is inferred from a role or prose.

The frozen local scope is the base/HEAD
`c3cc65875552ffa6b869b8f92e14f47722bedab0` plus the 85 Python/data/test
paths and SHA-256 values in the ignored review manifest. The reviewer
recomputed all 85 hashes at completion with no drift. This is local patch
review evidence, not a future PR's exact-head record.

The independent reviewer found no new P0-P3 defect. Scoped Polytail verdict:
`PASS-WITH-HUMAN-GATE` for the local reviewed patch only. Byte, range, order,
integrity and support semantics are unchanged; no C# loader, executor,
existing profile JSON, firmware payload or existing test expectation changed.
The admitted authoring checker remains the semantic owner reused from the
conversion tool; the formatter remains byte-identical to its delivered source.

Final independent commands, with process-only `.tmp/temp` and no
`PYTEST_ADDOPTS`:

- `python -B -m pytest tests/scripts/test_ic_files_fmt.py tests/scripts/test_ic_files_structure.py --basetemp=.tmp/reviewer-pytest -q -p no:cacheprovider`:
  92 passed in 62.48 seconds.
- `python -B scripts/check_ic_files.py --root profiles/ic-files`: exit 0,
  jsonschema engine; 60 documents, 175 pairs, 94 canonical routes, 38 expected
  identities, all 22 original negative controls.
- The same checker with `--force-fallback`: exit 0 with the same structural
  assertions and controls.
- `python -B scripts/ic_files.py fmt --root profiles/ic-files --check`:
  exit 0, no drift.
- `git diff --check`: exit 0. Primary privacy scan: 88 new/changed files,
  zero drive/account/machine-path matches.

At that checkpoint, residual gates were the two bugs above and the host's canonical verifier
rerun, future exact-head independent review/protected CI, and firmware-owner
approval of the final R3 push. No Golden execution, integration readiness,
commit, push, merge or publication is claimed.

The requested report destination outside the worktree rejected the write with
`PermissionError: [Errno 13] Permission denied`. The complete Traditional Chinese
report (under 400 words) is retained in ignored scratch as
`.tmp/report-nfc-ic-files-in.md`; the host must transfer it to the requested
destination. No sandbox bypass or permission/configuration change was attempted.

## Host integration note (2026-11-28 11:1x)

- The `verify.py` structure registration was removed. CI enforces the IC files through the repository-script pytest shards instead. This keeps `tests/scripts/test_authority_policy.py` (governance-owner) unchanged.
- Host evidence in the external test area: `test_ic_files_fmt.py`, `test_ic_files_structure.py` and `test_authority_policy.py` passed (105 tests). `python scripts/verify.py --structure-only` passed.
- Both bug records of this workstream are now fixed.


### 2026-11-30 review corrections (lane nfc-ici-p1)

State: committed as `18d86ab3b` and verified by the host; not a verification claim for later local corrections. The lane performed no Git write or dotnet execution.
Risk: R3 path classification for profiles; no runtime loader or firmware bytes changed.
Semantic owners: built-in profiles (`reuse`) for processor authority; the existing
structure C checker and formatter (`extend-owner`) for authoring validation and
located malformed-input errors. No second execution path or definition ID change.
Search: built-in profile `mapBinding`, `processorStages`, `integrityDisposition`,
IC layout includes, shared facts, tool invocations, route/reference inventories,
`general_merge_checks`, `validate_links`, and formatter diagnostic boundaries.

- NT51950: the first correction removed AB header/CRC runs and their private slices
  from nine non-AB layouts. The second correction also removes the stale
  `ab-header-crc` attachment from all eight AB layouts, retaining their authorized
  `nt51950-ab-combiner` run and adding `header-crc` unknown records. All layouts,
  including logical output, retain an explicit unknown treatment.
  Standard Merge has no processor stage or declared CRC algorithm/coverage;
  CtrlRAM retains its declared `recalculate-and-write` stage. Unknown remains unknown.
- NT51926: the cross-IC audit found five extraneous CtrlRAM binding-ID integrity
  declarations shared into unrelated layouts. Built-in Standard Merge and
  General Replace declare no stage; CtrlRAM already has its correct stage.
  Remove those extraneous declarations/slices/runs without changing the correct stages.
- Validation: require a Standard Merge integrity treatment other than the optional
  footer; bound every integrity `may-write` against its declared layout output or
  initialized workspace, using half-open ranges; compare runs where the existing
  inventory explicitly links built-in profiles (ten General Merge routes only).
  Negative controls assert specific diagnostics, never arbitrary KeyError/Exception.
  The fallback rejects unsupported schema keywords even in unselected branches.
  Malformed formatter inputs surface located FormatError for missing keys/depth.
- Four definition filenames were already renamed in the base: `nt51923-normal-tp-flash-header.yaml`,
  `nt51926-normal-tp-flash-header.yaml`, `nt51927-type927-tp-flash-header.yaml`, and
  `type-ab-tp-flash-header.yaml` now use `-tp-fw-header.yaml`. The confidential
  reference check classifies files by name; content did not change, and every
  offset is public in `profiles/built-in`. Definition IDs stay unchanged.
- Owner decision, 2026-11-27 (Taiwan local time): Standard Merge uses `run-date-local`
  for footer and filename. Built-in profiles still say `run-date-utc`; runtime does
  not read these files yet; ADR 0034 and `docs/contracts/composition-profile-v2.md`
  must be amended in the pull request that switches the loader.
- Lock at `18d86ab3b`: 60 entries; SHA-256 `62eefc0b2095e5c2a90b1882733706855e0f7479a97d5c5c7eee2221509e5ad7`. The formatter prints no semantic tree digest.
- Local formatter: `python -B scripts/ic_files.py fmt --root profiles/ic-files` passed, 60 source documents; final pass changed only the lock.
- Local diff inspection: `git diff --check` exit 0. No independent review was started; the host owns review of this correction.
- Host verification on `18d86ab3b`: formatter `--check`, checker in normal and forced-fallback modes, all 101 cases in `test_ic_files_fmt.py` / `test_ic_files_structure.py`, and `python scripts/verify.py --structure-only` passed. This supersedes the earlier local environment blocker; no dotnet result is claimed by this lane.
- Pending for subsequent local changes: host review, host build/test and package-catalog hash impact check,
  future exact-head protected CI and applicable firmware-owner approval. No Golden
  execution, integration readiness or publication is claimed.

### 2026-11-30 second correction (lane nfc-ici-p2)

State: local patch on `18d86ab3bd0a89753149fad5daf40dcff29f5370`; no commit,
index write, push, dotnet, delegated work or independent nested review. The host
owns review and integration. Preserve the pre-existing untracked first-lane report.
Risk remains R3 by path; these authoring sources still have no runtime loader.

Admission: reuse built-in profiles for stage identity/kind/invocation and allowed
write views; reuse `ExternalCombinerInvocationCatalog` for AB command offsets;
reuse `ctrlram-postbuild-v2/catalog.json` for NF source/target geometry.
Extend the existing checker and formatter as their single semantic owners.
Search covered all built-in `profileId` declarations, IC bindings/includes,
shared facts, tool invocations, `Tree.check_integrity`, `general_merge_checks`,
formatter document reads and error boundaries, and both scoped pytest modules.
No type, second execution path, support promotion or expected firmware bytes added.
Owned changes are the owner-listed IC files/scripts/tests, this log, delivery bug
records and the requested root report; all other paths remain read-only.

Corrections and evidence:

- Remove the three undeclared NT51950 AB invocations, three shared integrity
  records, twelve private slices and eight layout attachments. Retain all eight
  correct runs. The 512K/Desay runs use B offset `0x40000`; their three 4-byte
  `ab-combiner-work` writes start at `0x4A100`, `0x4A110`, `0x4A130`. The 1024K
  cascade and its Replace layouts use offset `0x80000`, with starts `0x8A100`,
  `0x8A110`, `0x8A130`. These match the three built-in stages' allowed-write
  views and the closed invocation catalog. Add unknown header/CRC to AB layouts.
- All nine logical outputs have inline unknown header/CRC records with empty
  write locations. Fixed-layout shared records retain their existing ranges;
  every reason now describes unknown coverage/algorithm while preserving the
  separate declared stage contract. Standard Merge rejects any `none` record,
  including one alongside an unknown record.
- Exact stage-set comparison covers 86 same-ID bindings / 104 pairs. All 49
  unmatched bindings are printed, rather than inferred from an IC or layout name.
  Existing ten General Merge checks and all 24 installed-engine negative controls
  still pass. Optional footer runs remain governed separately from processor stages.
- Scratch copies prove rejection: restoring NT51926's IC/facts/tool files from
  `bc12941c6` reports five extra CtrlRAM stages on Standard Merge; restoring
  NT51950's corresponding files from `18d86ab3b` reports extra `ab-header-crc`
  on AB Merge cascade. Both fail specifically in `processor_stage_checks`.
- Formatter required-key errors are converted only at configuration document
  access, with the actual key and configuration path. Internal lookup exceptions
  propagate; schema reference errors keep their existing located diagnostic.
- `git apply --3way` was attempted as requested but shared-index lock creation
  was denied. A read-only apply check found only the generated-lock hunk stale.
  The remaining hunks applied cleanly with `git apply --exclude=profiles/ic-files/ic-files.lock.yaml`;
  the formatter regenerated the lock. No shared index was changed.

NF patch evidence (all ranges half-open): source space `postbuild-nf-ctrlram`,
target space `output-image`. Catalog line numbers refer to
`profiles/built-in/ctrlram-postbuild-v2/catalog.json`; data lines refer to
`profiles/ic-files/tools/legacy-combiner.yaml` in this local patch.

| Command / instances | Catalog NF line | Source offset | Length | Target range | Added data NF lines |
| --- | --- | --- | --- | --- | --- |
| `nt51932-cascade-merge-crc`, IC Count 2 through 8 | 4979 (geometry 4983-4986) | `0x0` | `0x1F90` | `[0x1FC00, 0x21B90)` | 5696, 10465, 10740, 11051, 11398, 11781, 12200 |
| `nt51951-cascade-merge-crc`, IC Count 2 | 5307 (geometry 5311-5314) | `0x0` | `0x2A10` | `[0x22C00, 0x25610)` | 6330 |

The delivered patch adds eight NF blocks, not all five IC commands named in its
description. An owner question is pending about adding the remaining fifteen.
No additional block is invented or silently admitted. Regression tests compare
each delivered NF block's source offset, length and output range with the catalog.

Complete cascade audit: 58 distinct catalog command IDs, all represented;
96 distinct IC-document/invocation/command instances. Shared TP/full-flash
layouts are deduplicated by invocation, while topology-specific runs remain distinct.
Every common block's source offset, source length, target start and target length
matches. This table records both directions of block-ID differences:

| IC document | Distinct cascade commands | Catalog blocks missing in IC data | IC blocks absent by ID in catalog |
| --- | --- | --- | --- |
| `nt51917` | 13 | none | none |
| `nt51923` | 2 | none | none |
| `nt51925` | 3 | none | none |
| `nt51926` | 4 | none | none |
| `nt51927` | 13 | none | none |
| `nt51928` | 13 | none | none |
| `nt51929` (NT51919/29/32) | 6 | `nf`: NT51919 x7 and NT51929 x7; `diff`: all three merge commands x7 each | `diff-write-0` through `diff-write-6`, according to IC Count |
| `nt51950` | 2 | `nf` x1; `diff` x1 | `diff-write-0` |
| `nt51951` | 2 | `diff` x1 | `diff-write-0` |

The `diff`/`diff-write-*` entries describe a representation difference, not a
firmware parity verdict. Catalog NF authority for the remaining commands is at
lines 1463/1467-1470 (NT51919), 4814/4818-4821 (NT51929), and 5144/5148-5151
(NT51950). Lane `nfc-rx-bytes3` owns the DiffDLM staging decision. This lane
does not edit `postbuild-diffdlm` workspace declarations or those block slices.

Verification in this session:

- All commands set process `NFC_TEST_AREA_ROOT` to the owner-specified root,
  and `TEMP`, `TMP`, `TMPDIR` to its existing `temp` child. No persistent change.
- Initial selected regression run: 8 failed, 1 passed, 100 deselected, demonstrating
  the reported defects. Pytest automatically fell back to a worktree temp path;
  this is red evidence, not a canonical test-area pass.
- Explicit external `--basetemp` attempt: 7 failed, 2 setup errors, 100 deselected.
  The setup errors were `PermissionError: [WinError 5]` creating the specified
  directory; the data failures exposed emptied include selectors, subsequently fixed.
- Next temp-independent regression selection: 6 passed, 1 failed, 102 deselected.
  It exposed inappropriate fixed-layout write locations on logical output;
  inline unknown records fixed it without changing existing fixed-layout values.
- Final temp-independent subset: 20 passed, 91 deselected. This includes the
  two real-tree checker engine tests, formatter lock check, all new stage-set
  mutations, Standard Merge none rejection, logical unknown records and both
  delivered NF geometry tests. The full 111-case suite is not claimed.
- Direct checker, normal and `--force-fallback`: exit 0, 60 documents, 175 pairs,
  94 routes, 38 expected identities, ten General Merge baselines, 86 stage bindings,
  104 stage pairs, 49 not compared and 24 negative controls per engine. These
  direct runs preceded the final logical-output projection; the final subset's
  two subprocess tests verified the final projection with both engines.

The final subset used the exact standard pytest command below, adding `-k` whose
expression excludes every test function declaring `tree` or `tmp_path`, obtained
from the AST of those two modules. No test body or assertion is skipped inside
the selected cases. Temp-dependent execution awaits the pending task-only temp
exception or host rerun. Full host commands after the required environment setup:

```powershell
python -B scripts/ic_files.py fmt --root profiles/ic-files --check
python -B scripts/check_ic_files.py --root profiles/ic-files
python -B scripts/check_ic_files.py --root profiles/ic-files --force-fallback
python -B -m pytest tests/scripts/test_ic_files_fmt.py tests/scripts/test_ic_files_structure.py --basetemp="$env:TEMP/nfc-ici-p2-pytest" -q -p no:cacheprovider
```

Delivery bug records: `BUG-20261130-ici-p2-ab-stage`, `-stage-coverage`,
`-none-treatment`, `-logical-unknown`, `-integrity-reason`, `-keyerror-boundary`,
`-stale-state`, `-nf-blocks`, `-test-temp`. The last two retain open work.
Final local inspection: `git diff --check`, added-text privacy scan, allowed-path
inventory, probe cleanup and empty index diff all pass. The root report is
`report-nfc-ici-p2.md` (469 whitespace-delimited words). The regenerated lock has
60 entries, SHA-256 `9bb01b79afd2ed3126a81786b66ec75ad4692a05c0ea3003335ecd62cd331d98`.
No fresh structure gate, C# build, Golden execution, independent review,
integration readiness or publication is claimed for this local patch.

### 2026-11-30 third correction completion (lane nfc-ici-p3)

State: local and verified by the scoped Python gates; uncommitted patch on the
same base, preserving p2. No command needed an owner decision or was stopped.
This checkpoint supersedes p2's pending NF and task-temp questions for this delivery.

Authoritative memory-map evidence is
`profiles/built-in/ctrlram-postbuild-v2/flash-map.json`: NT51919 NF at line 245,
NT51929 at 970, NT51950 at 1140. Their `NF_Ctrlram.bin` ranges are always visible;
the staged source slice starts at zero and has the same complete NF length.
The catalog selectors at lines 1508, 4859 and 5189 select cascade for counts
2-8, 2-8 and generic cascade, respectively. Route inventory bindings at
`scripts/ic_files_routes.json:263`, `:1478`, `:1792` and `:1816` resolve the
named merge/CRC commands (the last two share NT51950's invocation).
Each count-specific NT51919/29 layout contains the full mapped NF region.
NT51950's TP and full-flash layouts share the same mapped NF region and run.
`LegacyCombinerPostbuildPlanCompiler.Resolve.cs:28` selects cascade;
`:120` retains non-DiffDLM blocks. The NF filter in
`BuiltInTpFlashMapCatalog.Postbuild.cs:165` affects source selection only.

All ranges below are half-open. Catalog references are in
`profiles/built-in/ctrlram-postbuild-v2/catalog.json`; data references are in
`profiles/ic-files/tools/legacy-combiner.yaml` after this correction.

| Command / instances | Catalog NF line | Staged source space / range | Output-image range | Added data NF lines |
| --- | --- | --- | --- | --- |
| `nt51919-cascade-merge-crc`, counts 2-8 | 1463 | `postbuild-nf-ctrlram [0x0, 0x1F90)` | `[0x1FC00, 0x21B90)` | 5006, 6666, 6941, 7252, 7599, 7982, 8401 |
| `nt51929-cascade-merge-crc`, counts 2-8 | 4814 | `postbuild-nf-ctrlram [0x0, 0x1F90)` | `[0x1FC00, 0x21B90)` | 5310, 8640, 8915, 9226, 9573, 9956, 10375 |
| `nt51950-cascade-merge-crc`, count 2 | 5144 | `postbuild-nf-ctrlram [0x0, 0x2A10)` | `[0x22C00, 0x25610)` | 6091 |

Relative to the saved p2 source snapshot: exactly fifteen blocks added (150
lines); fourteen NT51919/29 source includes reuse p2's fact set; two NT51950
includes use its new shared source fact set (`parts/nt51950.facts.yaml:1965`).
The four source data files have additions only, with no removed or changed
existing lines. Formatter rebuilt four of the lock's sixty entries.

Order comparison covers all 58 IDs / 96 instances. The fifteen omissions were
the only unexpected differences. Their corrected order is `normal`, expanded
`diff-write-0..N`, `vn`, `nf`, `header-copy`. Every other command's complete
block order matches. The existing DiffDLM representation remains unchanged;
this comparison does not claim parity of DiffDLM bytes or staging workspaces.

The checker now rejects missing or extra NF even in commands whose catalog NF
set is empty; checks every consuming layout's source offset/length and output
range; rejects changed block order and reordered DiffDLM record IDs. It compares
the catalog directly, without a copied NF allowlist. Two executable negative
controls delete a merge NF and add an unexpected NF to a header command. The
pytest mutation matrix also covers order, source offset, length and target.
The isolated `python -S` clone includes the catalog dependency and still passes.

Verification on the final code/data patch:

| Gate | Result |
| --- | --- |
| Before data correction: selected catalog/NF regressions | 4 failed, 2 passed, 28 deselected |
| First implementation run | Checker rejected a mistaken use of the hex formatter as a parser; selected tests: 4 failed, 8 passed, 22 deselected. Corrected to explicit base-16 parsing. |
| Corrected cascade regression selection | 12 passed, 22 deselected |
| Formatter | 60 documents; changed only the lock (four stale entries) |
| Formatter `--check` | Exit 0, no writes |
| Normal checker | jsonschema Draft 2020-12, exit 0 |
| Forced-fallback checker | fallback schema evaluator, exit 0 |
| Both complete pytest files | 121 passed, 0 failed, 0 errors, 0 skipped, 0 deselected |

Each checker reports 60 documents, 175 rule/layout pairs, 94 routes, 38 expected
identities, 18 shared parameters, 10 General Merge baselines, 86 stage bindings /
104 pairs, 49 stage bindings not compared, 58 cascade IDs / 96 instances /
44 NF blocks / 43 layouts, and 26 negative controls.

Exact local commands (process temp variables explicitly pinned to the
owner-authorized worktree temp after the external write probe was denied):

```powershell
$declaredTestArea = [Environment]::GetEnvironmentVariable('NFC_TEST_AREA_ROOT', 'User')
if ($declaredTestArea) { $env:NFC_TEST_AREA_ROOT = $declaredTestArea }
if (-not $env:NFC_TEST_AREA_ROOT) { throw 'NFC_TEST_AREA_ROOT is undeclared' }
$env:TEMP = Join-Path (Get-Location).Path '.tmp/nfc-ici-p3/temp'
$env:TMP = $env:TEMP
$env:TMPDIR = $env:TEMP
python -B scripts/ic_files.py fmt --root profiles/ic-files
python -B scripts/ic_files.py fmt --root profiles/ic-files --check
python -B scripts/check_ic_files.py --root profiles/ic-files
python -B scripts/check_ic_files.py --root profiles/ic-files --force-fallback
python -B -m pytest tests/scripts/test_ic_files_fmt.py tests/scripts/test_ic_files_structure.py --basetemp="$env:TEMP/pytest-final" -q -p no:cacheprovider --tb=short
```

Delivery bugs: `BUG-20261130-ici-p2-nf-blocks` fixed locally;
`BUG-20261130-ici-p3-cascade-checker` fixed locally;
`BUG-20261130-ici-p2-test-temp` resolved for this task by explicit owner exception.
External sandbox access remains denied; no persistent environment or verifier
policy change is claimed. The task's temp and saved p2 snapshot are removed at
completion. Root report: `report-nfc-ici-p3.md`.

Lock SHA-256: `57e058c93e506caec82d096b7e728fb18768cc61bc57a86bdb2f3c067d7f31c6`.
Every route retains the existing schema, reference, range, route, General Merge
and stage gates; cascades additionally require this catalog comparison. Host
must run `python scripts/verify.py --all` under the canonical external test-area
preamble for build/full verification. No dotnet, firmware execution, Golden,
independent review, integration or publication result is claimed by this lane.
### 2026-11-30 AB manifest admission (lane nfc-abfin2)

State: local work authorized; no Git write, dotnet or delegated review. The host
owns build, execution and independent review. Scope is study option A only.
Owner search: `ExternalCombinerInvocationCatalog` owns the closed host command
(`reuse`); Domain's nullable `ExternalProcessorInvocation.ProtocolPlan` and the
existing router/manifest host remain unchanged (`reuse`). `IcResolvedProcessor`
and both IC lowering entries extend their existing admission (`extend-owner`).
`V2BankReferenceAdmission`/`V2BankReferenceStages` remain the shared bank assembly
owners (`reuse`). A second command catalog, executor, CRC implementation or AB
protocol payload is rejected (`reject-duplicate`). Search covered those owners,
`IcRuleCompiler.Processors`, `AssembleRuleBankReplace`, neutral plan comparison,
and the certified-case execution harness. Profiles keeps its inward dependencies;
the caller projects the existing host catalog into immutable typed resolution.

The admission binds processor/tool/version, command family/mode/CRC, ordered
artifacts and B offset to the declaration, then checks stage, read authority,
equal bank geometry and exactly three B Header words. Null is admitted only for
that resolved manifest command; a postbuild run still requires its typed payload.
No profile, firmware byte, expected output/bound, support status, product plan,
host protocol or V2 compiler change is authorized. Existing certified direct AB
cases must execute through the IC plan and existing host. Remaining routes have
plan evidence only. Build/test results and independent review remain host gates.

Local completion checkpoint: the shared admission and immutable resolution are
implemented in `IcRuleCompiler.ManifestInvocations.cs`; both lowering entries
call it. The independent Bootstrap fixture reads the closed catalog and package
manifest and compares every YAML argv before supplying resolution. Six Merge
selections and twelve Replace bank selections require full neutral plan/naming
equality; the three certified direct AB cases now require real IC-plan execution
through the existing host, with exact expanded argv and full expected bytes and hashes. G3 retains all
1 MiB of certified output. Other AB rows have no direct output Golden.
Negative controls cover missing/unknown/mismatched resolution, tool metadata,
mode/CRC/order/offset, artifacts, stage/space, read/write authority, firmware
blocks, non-null AB payload and manifest evidence on a postbuild command.
Synthetic engine tests cover independent A/B data, selected-bank preservation,
three-word finalization, one finalizer and the retained cascade tails.

`git diff --check` passed on the local patch. No dotnet or verifier ran: dotnet
is forbidden for this lane and the user-level `NFC_TEST_AREA_ROOT` is absent.
The host must run the commands in `report-nfc-abfin2.md`, review the patch and
update the untouched route-regression pins after observing the new results.
No independent review, executed Golden pass or integration readiness is claimed.
The existing runtime/document assertion discrepancy is recorded as
[BUG-20261130-ab-manifest-crc-assertion-documentation](../bugs/BUG-20261130-ab-manifest-crc-assertion-documentation.md).
