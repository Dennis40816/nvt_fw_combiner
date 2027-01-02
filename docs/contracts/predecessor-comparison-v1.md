# Predecessor comparison contract v1

This contract implements [ADR 0078](../adr/0078-predecessor-comparison-for-1x-releases.md)
(Proposed). It defines two separate modes of one comparator, which share the
execution primitives of the ADR 0057 comparator and add no byte semantics of
their own:

- the **rolling mode** compares every 1.x release candidate with the previous
  published stable release and is a release gate;
- the **v0.9.16 1.x mode** checks, at fixed milestones only, that the
  candidate is still consistent with v0.9.16 under the immutable ADR 0057 plan
  and its separate [1.x amendment](v0916-parity-1x-amendment-v1.md).

| File | Role |
| --- | --- |
| `predecessor-comparison-v1.json` and its schema | the two modes, executor recipe, environment policy, per-side safety, typed rejection, interface status, failure codes |
| `predecessor-comparison-scenarios-v1.json` and its schema | the rolling coverage ledger: scenarios, decision 12's debt set, accepted and pending gaps, retired scenarios |
| `predecessor-comparison-declaration-v1.schema.json` | one declaration per release under `predecessor-comparison-declarations/` (in effect, R35-02) |
| `predecessor-comparison-report-v1.schema.json` | the comparator's payload-free report of either mode (in effect, R35-02) |
| `predecessor-published-release-inventory-v1.schema.json` | the commander's complete offline published stable release inventory for rolling mode |

The contract, the amendment and every report state `certification: none` and
`terminal: false`; the ledger and the declarations are inputs and make no
evidence claim. Nothing defined here is ADR 0057 terminal evidence, raises an
evidence rank, changes a capability-policy decision, or updates Golden bytes.
The ADR 0057 plan, its schemas, the parity workflow contract and the terminal
comparator keep their own authority unchanged.

## Modes

| | Rolling | v0.9.16 1.x |
| --- | --- | --- |
| Purpose | release gate for every 1.x release | consistency check at the 1.1.13 final candidate, at the deferred 1.2.0 release-approval milestone executed before the 1.2.2 release, and before RO-1 is decided (board decision 64) |
| Baseline | previous published stable release, rebuilt from its annotated tag | the plan's v0.9.16 tag, built with the amendment's baseline executor |
| Input authority | active canonical Golden and capability policy at the candidate commit, through the ledger | the plan's `canonicalInputAuthority`: policy and manifest read only at its `repositoryCommit` |
| Compared set | the ledger's scenarios | the plan's 37 routes with canonical input; its 27 `currentlyMissingRouteIds` are reported `not-covered` |
| TP-work routes | compared directly on complete outputs | the plan's proof kinds: exact output, or the TP-prefix transitive proof for the plan's transitive routes |
| A difference is acceptable when | a release declaration entry matching it exactly is committed | an exact plan or amendment row is reproduced exactly |
| Declaration | required | not read |
| Amendment | not read | required |
| Result | gate `clear` or `blocked` | `consistent`, `inconsistent` or `invalid`, never `pass` |

Both modes build the candidate from the exact candidate commit with the same
recipe, stage inputs the same way, apply the same per-side safety and compare
bytes the same way. They differ only in the rows above. A mode never reads the
other mode's disposition documents.

## Rolling mode

### Universe and coverage ledger

The universe is every route of the candidate's capability policy whose
authoring is `available` and whose publication is `supported` or `candidate`
(1.1.12 board decision 64). Hidden `internal` and `test-only` routes are
outside it. The universe is not the compared set.

The coverage ledger lists every scenario the rolling mode runs. A scenario is
one comparison unit, identified by
`<icId>:<workflowId>:<icCountVariant>:<mapVariant>:<evidenceCaseId>`, and
declares:

- the route key and its current `routeId`; route identities are stable, so
  the ledger never pins capability fingerprints, which change with reviewed
  profile updates and are reported as information only;
- `binding`: `route-evidence` when the active Golden route evidence names
  `evidenceCaseId` for the route, or `case` when a Golden case is used
  without a route-evidence link (the AB Normal cases, and the NT51950 Hiway
  and Display-OSD cases);
- `inputCaseId`, the direct case whose artifacts are the inputs (the source
  case of an alias);
- `planRouteId`, the ADR 0057 plan route the scenario came from, or `null`;
- the CLI profile and selection option and token, and for CtrlRAM Replace the
  base kind (`tp-input`, or `standard-merge` with the precursor map variant).
  These are declared facts; the comparator never infers them from a map or
  profile name;
- the ordered inputs, each with order, CLI slot, artifact id, size and
  SHA-256, and an `inputRevision` that starts at 1.

The ledger also holds decision 12's debt set: exactly the 27 route ids of
`canonicalInputAuthority.currentlyMissingRouteIds` in the ADR 0057 plan
(1.1.12 board decisions 12, 47 and 60). The exemption follows those exact ids
and passes to no successor, renamed or new route. `acceptedGaps` lists each
other universe route that is compared by no scenario, with the approving
version, the reason, the approval and its declaration entry.
`pendingAcceptedGaps` lists the universe routes still waiting for that
approval; while it is not empty, no run is a report of record.
`retiredScenarios` keeps every scenario removed from comparison, with the
retiring version, the reason, the approval and its declaration entry.

Rules:

1. **Partition**: every universe route is compared by at least one scenario,
   or else is in the debt set, an accepted gap or a pending gap; no route is
   in two of the last three.
2. **Completeness**: every universe route whose active route evidence names a
   case has a `route-evidence` scenario for that case.
3. **Monotonicity**: every scenario active in the baseline tag's ledger is
   still active with the same `inputRevision`, or its retirement or input
   revision is a coverage disposition declared by this release. A Golden input
   change updates the scenario's pinned inputs in the same pull request and
   increments its `inputRevision`.
   Every accepted-gap row must have `approvedInVersion` equal to the release
   it covers. An earlier release's approval carries over to no later release,
   successor or renamed route. A new or renewed gap row is an `accepted-gap`
   coverage change, declared with this release's entry, approval and CHANGELOG
   id (1.1.12 board decision 60, 1.1.13 decision 96, 1.2.x decision 251).
4. A scenario compares only what its inputs make comparable; it never makes a
   route Golden-verified.

The initial ledger has 39 scenarios over 37 routes: the 37 scenarios of the
1.1.12 v0.9.16 alignment, rebound from the plan's route identities to the
current routes (one declared rename, `nt51950-ab-merge-512k` to the single
axis of `nt51950-ab-merge-maps`), and the NT51950 Hiway and Display-OSD cases
(board decision 64). The 11 candidate routes without canonical inputs are
pending gaps until the owner's 1.1.13 approval.

### Baseline

The rolling baseline is the previous published stable release: the highest
annotated `vX.Y.Z` tag below the candidate `VERSION` that has a complete,
published GitHub Release. Its peeled commit must be an ancestor of the
candidate commit. Before R-5, the commander supplies the file through
`rolling --published-release-inventory FILE`, checked by
`published_inventory_failures` against the rules of
`predecessor-published-release-inventory-v1.schema.json`. The comparator only
reads duplicate-rejecting JSON; it never calls `gh` or accepts a token.
The declaration names the same tag and tag object.

The commander's GitHub App inventory producer must read every release page
before filtering stable releases, state root `complete: true` and `pagesRead`,
and verify each row's completeness before stating `complete: true`. It must
not substitute a default result limit for complete enumeration or hide a newer
stable release whose checks are incomplete. Credentials are removed before
the wrapper ends and never enter the comparator process. Offline completeness
is a producer statement with provenance; SHA-256 cannot prove that no page was
omitted. Release-owner review checks the pagination and completeness evidence.

The validator refuses a wrong repository, duplicate id or tag, a non-`vX.Y.Z`
tag, missing publication time, draft or prerelease, `complete` other than true,
and publication later than `collectedAtUtc`. Missing or invalid inventory in a
formal run is `PREDECESSOR_BASELINE_INVALID`. Selection starts from the highest
published stable version below the candidate, then requires that exact local
annotated ancestor tag; a missing or invalid tag never falls back to an older
release. A diagnostic run records the given tag without asserting publication.

Rolling reports carry `publishedInventory: {rawSha256, factsSha256}`, which may
be null only in diagnostic runs. `rawSha256` binds the complete file bytes;
`factsSha256` is the JCS SHA-256 of `{repository, releases}`, with the complete
release rows sorted by numeric version, excluding collection time and pagination.

### Inputs

Inputs come only from the active Golden at the candidate commit. The
comparator computes the authority descriptor from Git (commit, canonical root
tree, manifest blob, size, SHA-256), materializes the snapshot through the
existing ADR 0057 materializer and validates it once with
`scripts/canonical_golden_validation.py`. Each input is admitted by exact
path, size and SHA-256 from the ledger; any difference is
`PREDECESSOR_INPUT_INVALID`.

### Outcomes

For every scenario the primary output is compared completely. TP-work
scenarios are compared directly. CtrlRAM full-flash scenarios build their base
on each side with that side's own Standard Merge, and both base identities are
compared; a base difference is a difference even when the outputs are equal.

| Outcome | Meaning |
| --- | --- |
| `equal` | both sides produced the same complete output, and any bases are equal |
| `different` | both sides produced outputs, and the outputs or the bases differ |
| `baseline-rejects` | the baseline rejected the input with a typed product rejection; the candidate produced an output |
| `candidate-rejects` | the candidate rejected the input with a typed product rejection; the baseline produced an output |
| `both-reject` | both sides rejected the input with typed product rejections |
| `invalid` | a crash, timeout, tool, report, per-side safety, custody, identity or environment failure |

A route that no scenario compares is reported in the coverage section with its
reason (`debt-set`, `accepted-gap` or `pending-gap`), not as an outcome.

### Declaration

Each release commits `predecessor-comparison-declarations/<version>.json`
before its report of record is produced, even when its entry list is empty.
It names the candidate version, the baseline tag and tag object, and the raw
SHA-256 of the ledger. Each entry has an id `RP-<version>-NN`, which is also
its release-note token, and one kind.

`expected` binds each side's outcome: its output and its Standard Merge
precursor identities (size and SHA-256, or `null` when the side has none),
and for a rejection its stopping stage and issue codes, the sorted distinct
codes of its `error` issues (an output side has none). `differences` binds
each compared scope on its own: `output` for the primary output and
`precursor` for the precursor, each `null` or an exact difference with its
byte count, range count, range-list digest, the complete range list (which
may be longer than the report's first 32 ranges) and an attribution that
covers exactly those ranges. A precursor difference therefore requires both
precursor identities, and a precursor-only change is declared with
`differences.output` null; `precursor-carried` names a cause, never a
substitute for the precursor's own identities and ranges.

| Kind | Required content |
| --- | --- |
| `byte-difference` | the scenario ids, `expected` with both outputs, and `differences` with an output difference, a precursor difference or both |
| `baseline-rejects` | the scenario ids, `expected` with the baseline stage and issue codes and the candidate output, and a precursor difference when the precursors differ |
| `candidate-rejects` | the scenario ids, `expected` with the baseline output and the candidate stage and issue codes, a precursor difference when the precursors differ, and exactly one of a route withdrawal or a `knownIssue` |
| `both-reject` | the scenario ids, `expected` with both stages and issue codes, a precursor difference when the precursors differ, and a `knownIssue` |
| `scenario-retired` | the retired scenario ids; the ledger records the retirement |
| `input-revision` | the scenario ids whose inputs were replaced; the ledger records the new revision |
| `accepted-gap` | the accepted route ids and no scenario; the ledger records the gap |

Every entry carries the owner's approval as firmware owner: the board
decision, which is the authority, the role `firmware-owner` and the date. The
declaration cites the decision exactly; this citation is the approval form of
a release declaration (board decision 64).
[ADR 0078, decision 10](../adr/0078-predecessor-comparison-for-1x-releases.md)
requires firmware-owner and release-owner approval of the exact head for
amendment rows. The citation cannot replace that approval.
The release decision stays with the release owner.
A newly rejected input ships only as a known non-blocking issue approved for
that release; a declared issue never overrides a P0 or P1 bug, a required
Golden case or a protected check (board decision 57).

Each entry's id appears in the candidate version's CHANGELOG section under the
product change that caused it; the comparator checks that the id is present,
and review checks the text.

### Report of record and gate

The declaration and its CHANGELOG lines are committed first. The report of
record then comes from a formal run under the clean-settings policy against
the exact commit being released (board decision 59). It binds the candidate
commit and tree, the baseline tag and both executor identities, the
comparator script SHA-256, the SHA-256 of every contract it applied, and the
ledger and declaration digests. A report from another commit counts only
under a separate, exact and reviewed transfer contract; there is no automatic
fallback to any reduced comparison (board decision 58). Until the release
workflow runs the comparison, the gate is procedural (board decision 61).

Runs with identical source, admitted executors, inputs, disposition documents, published-release facts, settings facts and semantic results must reproduce deterministicSha256. The digest does not identify the complete serialized report or a workflow run. The release-workflow integration (WS-GOV batch R-5) binds that
digest into its run-scoped evidence envelope together with the run, attempt
and artifact identities. Until then the report alone cannot tell evidence of
another run on the same source apart, and this format makes no claim to reject
every wrong-run artifact.

The gate is `blocked`, with the codes of `predecessor-comparison-v1.json`,
when:

1. an outcome other than `equal`, or a coverage change, has no matching
   declaration entry (`PREDECESSOR_UNDECLARED_CHANGE`);
2. an entry is not reproduced exactly (`PREDECESSOR_STALE_DECLARATION`);
3. any scenario is `invalid`, with its own code;
4. the partition, a pending approval or an undeclared coverage change is open
   (`PREDECESSOR_COVERAGE_UNDISPOSED`), or completeness fails
   (`PREDECESSOR_COVERAGE_INCOMPLETE`);
5. an id is missing from the CHANGELOG (`PREDECESSOR_RELEASE_NOTE_MISSING`);
6. the baseline is not the declared previous stable release
   (`PREDECESSOR_BASELINE_INVALID`);
7. the report does not come from the exact release source or does not bind
   the required digests (`PREDECESSOR_SOURCE_MISMATCH`);
8. a formal run is requested while an interface below is proposed or pending
   (`PREDECESSOR_CONTRACT_PENDING`).

A report of record has `formal: true` and gate `clear`, which the report
schema only admits with a declaration digest, both per-user settings files
absent before and after, no pending gap, no failure, no `invalid` scenario and
a declaration entry for every scenario that is not `equal`.

## v0.9.16 1.x mode

For candidate version 1.2.2, the report of record uses milestone "1.2.0-release-approval", the deferred milestone of 1.1.12 board decision 201 and 1.2.x board decision 250. The report must be formal and consistent before 1.2.2 is released; all existing plan and amendment obligations remain mandatory. A formal run for candidate version 1.2.2 with any other milestone is refused with `PREDECESSOR_INPUT_INVALID`; the candidate version comes from the `VERSION` file of the candidate commit.

The mode is a historical consumer of the ADR 0057 plan, as ADR 0057 permits.
It materializes the plan's canonical input authority with the ADR 0057
materializer, selects the plan's 64 routes from the plan's pinned policy, and
resolves each route's inputs and CLI arguments with the ADR 0057 owners
(`resolve_canonical_route_input`, `_cli_arguments`). The candidate is the
exact commit under test built with the 1.x recipe; the plan's candidate
authority, package admission, protected build and attestations are never
read. The plan's candidate-side capability fingerprints bind its v1.0.0
candidate, so each side's compiled fingerprint and map id are information
only; the plan route id and fingerprint identify the plan row.

Each route gets one proof kind and one result:

| Proof kind | Routes | Consistent when |
| --- | --- | --- |
| `exact-output` | a bound plan route with no row below | both sides produce outputs of equal size and bytes |
| `exact-output-with-approved-semantic-correction` | a route named by the plan's `approvedSemanticCorrections` row or by an amendment row | `compare_approved_semantic_correction_payloads` passes against that exact row: both hashes, the byte count and the complete range list |
| `tp-prefix-transitive` | a plan `transitiveRoutes` route with canonical input (4 today) | the full route is consistent and `compare_transitive_payloads` passes: the candidate TP output equals the candidate and the baseline full-output prefix, and the candidate full-output tail equals its base |
| `canonical-binding-not-applicable-to-v0916` | a route named by an amendment `baselineNotApplicable` row | the run reproduces the row: the same binding, both precursor identities, the baseline's rejecting stage and issue codes, and the candidate output |
| `not-covered` | the plan's 27 `currentlyMissingRouteIds` | never run; neither consistent nor inconsistent |

A route is `inconsistent` when it runs but does not meet its proof: differing
outputs, a rejection or a failed transitive check that no exact plan or
amendment row explains (`PREDECESSOR_UNAPPROVED_DIFFERENCE`), or a row that is
not reproduced exactly (`PREDECESSOR_AMENDMENT_MISMATCH`). A route is
`invalid` when a side fails for a reason that is not a product result, with
the codes of the shared execution failures. The report is `consistent` only
when every run route is consistent; any `invalid` route makes it `invalid`,
otherwise any `inconsistent` route makes it `inconsistent`. The amendment's
plan binding is checked before any route runs; a mismatch stops the mode with
`PREDECESSOR_AMENDMENT_MISMATCH`. Rows are never widened into patterns, and a
row that no longer reproduces needs a new owner decision.

For a `tp-prefix-transitive` route, the proof can run only when the candidate
TP output and both outputs of the plan's full route exist. A runnable proof
is never missing, including on an `invalid` route. If the proof cannot run,
`transitive` is `null` and no computed proof is supplied: a typed rejection
makes the route `inconsistent` with `PREDECESSOR_UNAPPROVED_DIFFERENCE`, and a
shared execution failure makes it `invalid` with its execution failure code.
A `consistent` route carries a passing proof and a consistent full route.
The schema expresses the candidate-side structural conditions and requires a
passing proof for `consistent`; the single validator checks availability
against the full route named by the plan, the TP length and computed evidence.

## Shared execution

### Executors

Every CLI is built by the comparator itself from exact Git authority: the
rolling baseline from its annotated tag, the v0.9.16 baseline with the
amendment's executor, and the candidate from the exact candidate commit, each
in a fresh detached Git worktree. The 1.x recipe is the locked restore and
Release build of `predecessor-comparison-v1.json` (with
`ContinuousIntegrationBuild` and `PathMap`). A pre-existing `bin` or `obj`
path, a dirty tree, a restore that rewrites a lock file, or a failed build is
`PREDECESSOR_EXECUTOR_INVALID`. The source's own `NuGet.config` puts the
restored packages in the top-level folder `.packages` of the worktree, which
Git ignores (`executor.restorePackageFolder`). That folder must be absent
before restore; its files are restore products, identified by the lock bytes,
and are not source files of the v0.9.16 source comparison below. The CLI apphost hash alone never identifies an
executor; the runtime-closure digest does.

A source that has `core-packages.json` first runs its own
`scripts/fetch_core_packages.py`, which downloads the Core packages into the
ignored `artifacts/core-packages/` folder and checks each hash; a failure is
`PREDECESSOR_EXECUTOR_INVALID`. An AB Merge Build of a source whose CLI declares
`--loose-files` adds that option, because such a CLI accepts `--output` only with
it. Baseline and candidate arguments can therefore differ by this one option; the
compared bytes are still the file named by `--output`.

Compiler-host pinning and [baseline executor v2](v0916-baseline-executor-v2.md)
are in effect together under decisions 63 and 79. Every comparator-built
executor preflights the selected dotnet installation with `--list-runtimes`
for framework `Microsoft.NETCore.App` exactly `10.0.11` and `--info` for the
same host's `x64` architecture. Restore/build alone receive
`DOTNET_ROLL_FORWARD=Disable`; build appends `-p:UseSharedCompilation=false`
and `-nodeReuse:false` and `-p:RuntimeFrameworkVersion=10.0.11` once; the
`RuntimeFrameworkVersion` value must equal `compilerHost.requiredRuntime.version`.
The release owner approved `-p:RuntimeFrameworkVersion=10.0.11` on 2026-10-02
(board decisions 275 and 277, extending decision 79). It applies to every
program the comparator builds: the v0.9.16 baseline, the 1.x baseline and the
candidate, and only to those builds. `compilerHost.boardDecisions` records
decisions 79, 275 and 277; the executor v2 JSON, schema and raw amendment
binding carry the same approval.
Every path restores the previous environment.
Missing runtime or a wrong architecture refuses with
`PREDECESSOR_EXECUTOR_INVALID`, without installing or selecting another host.

Since 1.1.13, the 1.x build runs the framework-dependent prebuilt profile
catalog generator, which requests runtime `10.0.0` and cannot start while
roll-forward is disabled. Fixing the runtime framework version to the pinned
patch lets it run on `10.0.11`. The self-contained CLI already takes runtime
`10.0.11` from the SDK, so its closure is unchanged; the v0.9.16 closure pin
is reproduced with the property: 431 files, 88367164 bytes, SHA-256
`18da112302672766db191872d6b7973ca05effa257293b09161904545eb2c3b0`.

The comparator enables Git's `core.longpaths` for its own Git commands through
Git's environment protocol (`GIT_CONFIG_COUNT`, `GIT_CONFIG_KEY_n`,
`GIT_CONFIG_VALUE_n`) and restores the environment afterwards. The Golden
tree has paths of about 200 characters, so a worktree under a temporary root
passes the Windows limit of 260; no configuration file is changed, and
identities come from Git objects.

For a failed executor process or capture, stderr names the command's first
three arguments and shows the last 30 lines of each captured stdout/stderr
stream, decoded as UTF-8 with replacement; these diagnostics never enter the
report, and the existing refusal is preserved.

`scripts/predecessor_pdb_probe.py` reads every managed assembly declared by the
built CLI `.deps.json` project graph in the measured closure. It parses PE
entry type 17, inflates `MPDB` raw deflate and reads portable metadata streams
`#Pdb`, `#~`, `#GUID` and `#Blob`. CustomDebugInformation kind
`B5FEEC05-8CD0-4A83-96DA-466284BB4BD8` supplies null-terminated UTF-8 options
only when its `HasCustomDebugInformation` Parent is Module RID 1 (tag 7)
and `#Pdb` declares exactly one external Module row. Nil parents, other tags,
other RIDs and absent or invalid Module row counts refuse compiler-host evidence.
`runtime-version` must equal the pinned servicing version; `compiler-version`
is the compiler identity, while `version` is the options format version.
Empty graphs, missing or ambiguous PDB/options, corrupt metadata and mixed
or unpinned hosts refuse the executor. The probe starts no process.

Activation needs the firmware owner and the release owner to approve the exact
head of the last push, as the
[1.x amendment](v0916-parity-1x-amendment-v1.md) states with its evidence list.
The [authority policy](../governance/authority-policy.json) classifies a change
that touches only `docs/contracts/**` as R2 without an owner role, so the
authority check does not ask for that approval by itself.
R35-09 rehearses actual builds before formal reports.

The 1.x identity is measured; the v0.9.16 v2 identity is pinned in its contract.
Rolling mode implements the comparison with the baseline release's own
**predecessor comparison report**, opt-in through `--baseline-report FILE`.
That report's `candidate.version` must equal the selected baseline tag's
version, and its `candidate.executor` is compared with the rebuilt baseline's
`Executor.identity`. Either predecessor report mode (`rolling` or `v0916-1x`)
may record a 1.x candidate. The report must identify schemaVersion `1.0`, kind
`predecessor-comparison-report`, certification `none` and terminal `false`.
This is an identity check, not admission of the report's outcomes or evidence
rank, and does not authenticate publication; the commander supplies the
correct release artifact and verifies its provenance.

All eight identity members other than `tagObject`, including every nested
authority tree and compiler-host value, must equal exactly with their types.
`tagObject` must be present and either `null` (the candidate report predates
tagging) or the rebuilt baseline's annotated tag object. Another non-null tag
refuses. Missing or null required values, an unreadable/malformed report or
duplicate JSON members refuse with `PREDECESSOR_BASELINE_IDENTITY_MISSING`;
a different value, unexpected identity member, wrong candidate version or
report family refuses with `PREDECESSOR_BASELINE_IDENTITY_MISMATCH`. Refusal
occurs after the baseline rebuild, before building the candidate or running
any scenario; no comparison output report is written. A successful opt-in run
records the exact input report bytes' SHA-256 as optional
`baselineIdentityReportSha256`, retained in `deterministicSha256`.
Without the option that member is absent and no own-report comparison is
claimed. Making this mandatory remains deferred until local and hosted
builds are shown to match; ADR 0057's default/terminal path is unchanged.

**Not implemented for the v0.9.16 baseline family:** its own CLI
`CompositionRunReport` records no program identity also produced by the
rebuild. AssemblyVersion, FileVersion and InformationalVersion come from
`Directory.Build.props`/`VERSION`, but are not recorded in that report.
Current build-admission assembly metadata (`NfcBuiltInTrustIndexSha256` and
`NfcBuiltInManifestSetSha256`) identifies profile admission inputs and is
likewise not a report program identity. `Executor.report_version` (`v0916` or
`1x`) selects the report reader; it is host-declared, not a field the program
writes. ProfileVersion and CompilationFingerprint identify profile/compiled
firmware facts, not the program. The v2 contract's pinned CLI, managed-assembly
and closure hashes are external build evidence, not a v0.9.16 self-report.
No comparison is invented from them, and `v0916-1x` has no baseline-report
option. A 1.x CLI Preview/Build report also lacks these program fields: the
common fields below are in the predecessor report, not the CLI report.

| Contract `recordedIdentity` | Own predecessor report `candidate.executor` member | Rebuilt value from `_build_executor` |
| --- | --- | --- |
| `authorityTrees` | `authorityTrees` | the Git tree ids of `external-tools`, `profiles`, `src` and `tools/crc-worker` at the commit |
| `cliSha256` | `cliSha256` | SHA-256 of the built `cliAssembly` |
| `commit` | `commit` | the built commit (the peeled commit of a tag) |
| `compilerHost` | `compilerHost` | verified `runtimeVersion`, `compilerVersion` and positive `verifiedAssemblyCount` |
| `lockFileSetSha256` | `lockFileSetSha256` | the lock-file set digest below |
| `resolvedSdkVersion` | `resolvedSdkVersion` | the SDK version `global.json` resolves in the worktree |
| `runtimeClosureSha256` | `runtimeClosureSha256` | the ADR 0057 closure digest: JCS SHA-256 of `{path, size, sha256}` for every file under `runtimeClosureRoot`, by relative path |
| `tagObject` | `tagObject` | the annotated tag object, or `null` for an untagged candidate |
| `tree` | `tree` | the commit's root tree |

`lockFileSetSha256` is the JCS SHA-256 of the array of `{path, size, sha256}`
objects, one for every Git-tracked file matching `src/*/packages.lock.json`
at the built commit, taken from the Git blob bytes (so checkout line endings
cannot change it), sorted by path in ascending ordinal order. For 1.x any lock change is `PREDECESSOR_EXECUTOR_INVALID`. For v0.9.16 exactly the seven v2 rewrites are required after restore and build; all other locks stay equal to their blobs. The digest still uses all eight original Git-blob locks, never post-restore bytes.

### Inputs, processes and environment

Every process receives its own read-only staged copy of its inputs, hashed
before and after; the repository Golden file is never a process input, and
firmware inputs and outputs never enter Git or an uploaded artifact.

A report is compared with its staged inputs by position. A CtrlRAM Replace CLI
sorts its bindings by slot id (ordinal) whatever the order of its arguments,
so its report lists `reference-base` first and the replacements by name. The
comparator therefore stages, passes and expects CtrlRAM Replace inputs in that
order, also when the reviewed binding names them in another one. A 1.x CLI
sorts a Merge report by address space id (ordinal), so the comparator stages,
passes and expects Merge inputs of a 1.x executor in that order too. A
v0.9.16 executor keeps the binding order for Merge inputs.

Each CLI process gets fresh comparator-owned temporary directories under a
temporary root of at most 64 characters, and a working directory inside its
staging root. The legacy Combiner fails when an argument path reaches 260
characters, which the CLI's temporary layers reach from a root of about 111
characters (`BUG-20260926-legacy-combiner-long-path`); a longer root is
refused before any process with `PREDECESSOR_ENVIRONMENT_INVALID`.

A 1.x or v0.9.16 CLI finds its external tools by looking for a directory named
`external-tools` in its base directory and then in each parent; per-user
settings take no part. Each CLI process therefore gets, beside its staged
runtime closure, a read-only copy of the `external-tools` tree of its
executor's commit, taken from the Git blobs
(`executor.externalToolStaging`). The copy is held under the same custody as
the runtime closure and is hashed before and after the process; a change is
`PREDECESSOR_EXECUTOR_INVALID`. The directory is created even when the commit
has no tool file, so the search never reaches a directory outside the staging
root. The closure digest and the `authorityTrees` identity are unchanged: the
tree is already identified by its Git tree id.

A side is a **typed product rejection** only when a Preview or Build process
exits with a nonzero code and a written report that carries at least one
`error` issue, and no issue code of the report is a process failure listed in
`typedRejection.processFailureIssueCodes`. The list holds
`external-tool.process.failed` and `external-tool.process.start-failed`, at
any severity. The P-0.5 spike saw the former inside written reports when an
argument path reached 260 characters. A process that crashes,
times out, exits without a report or reports a process failure is
`PREDECESSOR_PROCESS_FAILED`; it is never a rejection and can never be
declared or approved.

For a rejection with compiled operations, there are three cases:

- With no `Skipped` row, operations that ran and mutation rows remain admitted
  under the existing typed rejection and per-side safety rules when publication
  was blocked and no output file was committed.
- With every row `Skipped`, decision 272 requires all five conditions: the
  process exits nonzero; its written report carries an `error` issue; every
  operation is `Skipped`; there is no write record (no mutation row, processor
  command or output difference); and no output file exists for that side.
  No output file means absent `Output` or `Committed: false`, with no captured file.
- A report mixing `Skipped` rows with rows that ran is `invalid`.

The commander's reading of decision 272, presented for firmware-owner approval
with this pull request, is that a row that did not run is evidence of neither a
read nor a write. Only a report meeting all five conditions above is exempt from
capacity, work-space admission and semantic range/overlap checks for those rows,
including the processor write-range audit. Schema and identity checks (including
intrinsic named half-open range format), known
operation kinds, `Skipped` status, strictly increasing integer sequence numbers,
the five conditions themselves and every process check (exit code, stderr and
staged inputs) remain required. A report missing any condition receives no
exemption and retains the existing range validation. This reading applies only
to the predecessor comparator's opt-in; the ADR 0057 default path is unchanged.

The comparator opts into the shared projection check's `skipped_rejection`
only after proving these conditions. A skipped processor may describe its
declared ranges without an executed command; this supplies no execution authority.
The ADR 0057 default normalization and projection checks still refuse that shape.

The CLI reads `event-buffer-format.v1.json` and `toolchain-runtime.v1.json`
from the local application-data folder. The P-0.5 spike confirmed that
`LOCALAPPDATA` or `APPDATA` alone does not redirect that folder and that
`USERPROFILE` does only on some machines, so the comparator never redirects
it. A formal run requires both files to be absent before and after the run; a
run with either file present is diagnostic only, and a file that changes
during any run is `PREDECESSOR_ENVIRONMENT_INVALID` (board decision 59). The
check reads the two files, not the folder: other programs of the same user can
write to the folder during a run, as the P-0.5 spike observed. A 1.x CLI that
refuses a malformed settings file exits without a report and names its code
only on stderr (the spike saw `AB_FORMAT_CONFIGURATION_INVALID` and
`capability.readiness.runtime-dependency-blocked`); the side is invalid, never
a rejection, with `PREDECESSOR_ENVIRONMENT_INVALID` when a settings file is
present and `PREDECESSOR_PROCESS_FAILED` otherwise.

### Per-side execution safety

Each side must pass per-side execution safety before its result counts. The
owners of the shared sequence, compiled-authority and range checks are the ADR
0057 functions in `scripts/v0916_parity_certification.py`, reused without a
second implementation. The comparator's staged-command identity check
(`_executed_command_failures`, item 4) and processor write-range audit
(`_processor_write_audit_failures`, item 5) live in `scripts/predecessor_validation.py`:

1. **Independent compiled authority.** A typed Preview of the same executor
   with the same staged inputs and arguments produces the compiled operations
   (the authority). `validate_report_sequence` requires the Build report's
   operations to be the Preview's, in order, and its mutations to follow that
   order, and `validate_report_projection_against_compiled_authority` requires
   the Build projection's compiled operations to equal the authority's
   exactly and every mutation to lie inside its own operation. Decision 272's
   no-write typed rejection opts into `skipped_rejection`: only the operation
   status and execution-only command records may differ from a succeeded Preview, every observed operation must
   be `Skipped`, and there may be no mutation, command, output difference or
   output file. The nonzero-exit and report-error requirements above still
   apply; the compiled operation identities, order, ranges and other fields
   remain bound to that Preview. In particular, a processor that ran in the
   Preview may have commands there and none in the skipped Build; its processor
   declaration and allowed ranges must still match exactly. A report that
   widens its own operation or processor ranges together with its mutations
   is therefore rejected even though it is self-consistent. A processor's
   writes are held to the authority's allowed write ranges by the audit of
   item 5, because its written mutation row is its whole operation target;
   the comparator asks the range function for that with
   `audited_processor_writes`, and the terminal path keeps its default. A written
   mutation row names its operation and carries no sequence, so the validator
   gives each row the sequence its own report declares for that operation
   before the order check; a row that names an undeclared operation fails it.
2. **Report ranges.** `validate_semantic_report_ranges` checks that every
   range is half-open, inside its address space's capacity and contained in
   its operation, and that a processor's read ranges and its write ranges do
   not overlap among themselves. Operation targets are compared inside their
   own address space, in strictly increasing integer `sequence` order: a target may overlap an earlier
   target only when its operation declares the `ReplaceExisting` overlap
   policy, as a map does when it copies the DP container and writes the TP
   over part of it. As in `CompositionOperation.GetProfileOverlapError`,
   `CopyRange`, `ReplaceRange`, `PatchScalar` and `TransformScalar` with
   `ReplaceExisting` require their target to be fully contained in one earlier
   target in that space. Partial cover and cover assembled from adjacent earlier
   targets are refused for those kinds; `FillRange` and unknown kinds with
   `ReplaceExisting` are refused.

   `RunExternalProcessor` with `ReplaceExisting` instead requires an earlier
   overlapping target, without full cover of its target or every allowed write.
   `V2CompositionPlanCompiler.RuntimeReferenceReplace` validates overlaps only
   for version-edit `PatchScalar` and mapping `ReplaceRange` operations before
   appending postbuild processors. It seeds the output with
   `ImageInitialization.Reference`, which is not an operation row. A CtrlRAM
   Replace report therefore needs no invented `copy-reference` operation.
   The processor's allowed writes remain constrained by the audit in item 5.

   Every policy other than `ReplaceExisting` compares operation targets,
   including a processor's whole target: disjoint allowed writes do not admit
   a processor target overlapping an earlier target or a later copy into that
   processor target outside its allowed writes. No earlier overlapping target
   for `ReplaceExisting`, and any other target overlap, are refused. The comparator asks for
   this rule with the function's `declared_overlap` option; the ADR 0057
   terminal path keeps its default, which refuses every overlap.

   A report declares no capacity for the work address spaces of AB Merge,
   `tp-b-work` and `ab-combiner-work` (`perSideSafety.writtenReportRules`,
   1.2.x board decision 261). No capacity is invented for them: a range in
   such a space must lie inside one range the same side's Preview declares
   there, as an operation source or target or a processor read or write
   range. The Preview's own ranges are the declaration; a Build range
   outside them, and a range in any other address space that is neither an
   input nor `output-image`, is refused. A Preview's `output-image` bound is
   the extent of its targets in `output-image` only.
   Decision 273 adds `a-bank-work` and `b-bank-work` only for the declared
   `v0.9.16` baseline executor (`report_version="v0916"`, selected by the
   mode's executor identity). No filename or version string inside a report
   can select these names. The same Preview containment rule applies; every
   other executor refuses them.
3. **Capture.** The report agrees with the captured inputs and output, and a
   side that produced an output carries no `error` issue. A Preview, or a run
   that stops before it writes, describes the output it would write with
   `Committed: false` and leaves no file; that description is not a file
   identity and is not compared with a capture. A described output without a
   file and with any other `Committed` value, or an output file whose report
   is not `Committed: true`, is `PREDECESSOR_REPORT_INVALID`.
   In addition, decision 274 requires each same-side Preview/Build pair,
   including the precursor pair, to agree on output size and SHA-256 when the
   Build committed an output file. A successful Preview must describe its
   output prediction for every executor, including v0.9.16. An
   uncommitted failed Build's empty output description is not compared with
   the Preview prediction. Either mismatch is `PREDECESSOR_REPORT_INVALID`
   with `Build output size or hash differs from Preview prediction`. A successful
   Preview without a prediction is `PREDECESSOR_REPORT_INVALID` with
   `successful Preview has no output prediction`; there is no v0.9.16 exception.
4. **Executed commands** (decision 261). The executable of every executed
   command must be one of the external tool files the comparator staged for
   that process and checked by hash before and after it; the path text alone
   is not trusted. Its working directory must lie below the temporary
   directory the comparator created for the process. Its file arguments
   (the absolute paths among its arguments) must lie in the working directory
   or below it, and no path may step back with `..`. `Arguments` must be a list
   of strings. Any other argument is a
   plain token: one that could name a file elsewhere (a path separator, a
   drive colon, `.` or `..`, a reserved device name with or without an
   extension in any case, including `COM0` and `LPT0`, a leading `@`, or any `%`)
   is refused. The value after a leading `-x`, `--name=`, `--name:` or `/name:`
   is also refused if it is a reserved device name (with or without extension,
   any case) or contains a `..` path segment. A repeated command is
   kept, and the Build's commands are compared with the Preview's in the
   order they appear. A processor operation without an executed command is
   still refused.
5. **Write-range audit of an external processor** (decisions 261 and 271). A written
   mutation row of a processor is its whole operation target, so the audit
   reads the ranges the report lists under `OutputDifferences`, and only the
   ranges: the content previews of those rows are never read or kept. Each
   listed range must lie inside one write range that the Preview allows a
   processor in `output-image`. A processor whose mutation row reports
   changed bytes must have a listed range inside its own allowed write
   ranges; an `output-image` processor that lists none for its changed bytes
   is still refused. Before exempting a processor mutation with zero changed
   bytes, its before and after SHA-256 must be equal in each stage. Different
   hashes with a zero count refuse even when both Preview and Build report the
   same false count and omit every output difference. This applies to output
   and work-space processors; work-space read/write checks still run for zero
   changes. The comparator computes no byte difference of its own.

   For a processor targeting a declared work address space, decision 271
   instead reads the compiled operations in Preview order, regardless of its
   mutation's changed-byte count. Every later operation that reads that work
   space must read a range completely inside one of that processor's allowed
   write ranges; spanning two ranges is refused even when they are adjacent.
   No later operation may write that work space. The audit classifies
   `CopyRange`, `ExclusiveMerge`, `ReplaceRange`, `TransformScalar`,
   `FillRange`, `PatchScalar` and `RunExternalProcessor`. An `ExclusiveMerge`
   reads through its slots, so each slot window in that work space must lie
   inside one allowed write range. An unknown kind, missing range or unnamed
   address space refuses. The `output-image` output-difference audit is unchanged.

   **Owner decision 278 (2026-10-03): v0.9.16 baseline exception.** A later
   read of `ab-combiner-work` may instead be exactly the whole B bank
   `[262144, 524288)`, even when it exceeds the processor's allowed write
   ranges. This reuses decision 273's gate: the declared baseline executor's
   `report_version="v0916"`, passed as `v0916_executor` to the existing audit,
   never a filename, route name or version string inside the report. No other
   range (including a one-byte extension or reduction or the A bank), work
   space, rolling or 1.x executor receives this exception. Later writes to
   `ab-combiner-work` remain forbidden, and the candidate keeps the full
   decision 271 audit. Preview/Build authority, range and declared-overlap
   checks remain in force; complete outputs are still compared byte for byte.
   The serialized `workAddressSpaceAudit.laterReads` retains the general
   decision 271 rule; this section defines its decision 278 exception without
   changing the report or executor format.

   **Current refusal is stricter than decision 261:** the audit holds every
   `OutputDifferences` row to processor write ranges, including a non-processor
   row such as `DeclaredReplacement`. It does not filter rows by their producer.
   The product's `CompositionRunService.CreateOutputDifferences` returns an
   empty list for every Merge and whenever output and reference lengths differ.
   The empty work-space evidence question is resolved by decision 271 above.
   Non-processor output differences and missing differences for a changed
   `output-image` processor retain their existing refusals.

6. **Request identity.** Every Preview and Build report names the request that
   was run. `IcId` equals the request's IC, `ModeId` and `ExperienceId` equal
   its workflow, and `CompositionKind` is `Replace` only for `ctrlram-replace`
   and `Merge` otherwise; these are the ADR 0057 identity tokens, compared by
   the helpers `expected_report_identity` and `report_identity_mismatches` in
   `scripts/v0916_parity_certification.py`, which the terminal path also uses.
   The check covers the precursor stages. A report that arrives without a
   request identity is refused. A request without `icId` or `workflowId` is
   refused with `PREDECESSOR_INPUT_INVALID` before any staging.
   `ProfileId` is bound to the request only when the request carries
   `resolvedProfileId`. Production does not bind it today. The CLI is given a
   selector while a report names the resolved profile, so the two cannot be
   compared. No scenario or route declares the resolved profile, and the
   request builders do not forward one. A request without it still requires
   each Build `ProfileId` to equal the `ProfileId` of the same side's Preview
   in the same phase. A CLI that resolves both stages to another profile of
   the same IC and workflow is therefore not caught. The same holds when a CLI
   ignores the selection token or the map variant and builds another variant
   of that IC and workflow on both sides: neither the selection token nor
   `MapId` is bound to the scenario. Closing these gaps needs a
   resolved profile declared per scenario or route and per side (baseline and
   candidate can differ), forwarded by the request builders. That is an
   owner-approved schema and ledger change, tracked as a separate issue.

A failure is `PREDECESSOR_REPORT_INVALID` and makes the scenario or route
`invalid`. The versioned report reader only converts a report version's
format into the normalized projection these functions read. It may not relax,
skip or reorder these checks. The reader and the report and declaration
schemas and both executor interfaces are in effect
([Interface status](#interface-status)).

#### Report reader v1

`scripts/predecessor_report_reader.py:read_cli_report` takes an already-loaded
written JSON report and the executor's declared `report_version` (`v0916` or
`1x`), never inferred from the payload. JSON is loaded by the ADR 0057
duplicate-rejecting loader. The returned `ReadReport` carries:

- `reader_version`: `cli-v0916-v1` or `cli-1x-v1`;
- `projection`: `compiledOperations`, `compiledMutations` and
  `compilationFingerprint`, consumed by the existing per-side checks;
- `context`: report identity, input/output identities, times, composition
  kind and optional `mapId`, the executable and working directory of each
  executed command, and the range of each output difference, for the
  caller's capture, command and audit checks;
- `issues`: each report issue's exact code and lower-case severity (`error`,
  `warning`, `info` or `unspecified`), with `source: report`;
- `unknown_members`: sorted JSON pointers naming unknown optional members,
  without their values. JSON pointer escaping uses `~0` and `~1`.

The required top-level members are the ADR 0057 report members; `MapId` is
optional on both formats and is `null` in the context when absent. No map id
is invented for v0.9.16. The 1.x extensions `AbMergeFormat` and
`SourceEnvelope` are unknown optional members recorded by name, without
becoming authority. Unknown members in input, output and issue objects are
likewise recorded and excluded. An unknown member in an operation or mutation
object, or in a range, provenance or command object inside one, is refused
with `PREDECESSOR_REPORT_INVALID`: those rows carry write authority, and the
ADR 0057 normalizers' exact-member rule is not relaxed. Known presentation
members (`OriginalFileName`, `FileName`, `Message` and an issue's
`OperationId`) are ignored; `Validations` and `OutputNaming` remain
unconsumed and supply no authority. Of an `OutputDifferences` row only
`Range` is read, as an exact `Start`/`Length`/`EndExclusive` triple; a row
without one is refused, and no other member of the row, in particular no
content preview, is read or kept.
Required members are never supplied by an optional extension.

A written 1.x `ExclusiveMerge` operation row may carry exactly
`ExclusiveMergeSlots`, `ExclusiveMergeWriteRanges` and an optional `Issues`
list. No other operation kind may carry these members. The row's write
authority is `ExclusiveMergeWriteRanges`, not `TargetRange`. `TargetRange` is
only the outer bounds of the slot destinations, and the gaps between slots are
never written. The reader refuses the row unless it has at least one slot,
unique slot ids, each source window as long as its destination, no row-level
source, write ranges equal to the slot destinations ordered by start with
touching or overlapping ones joined, and a `TargetRange` equal to their outer
bounds. The range checks compare each write range, not the outer bounds, with
other targets, and an `ExclusiveMerge` with `ReplaceExisting` is refused.
The row's mutation must name the outer bounds, and its changed-byte count may
not exceed the total length of the write ranges. The ADR 0057 terminal path
refuses `ExclusiveMerge` rows.

The reader reuses `normalize_raw_operation` and `normalize_raw_mutation`, the
ADR 0057 public aliases, without copying their implementations. It asks the
operation normalizer for the command shape a CLI writes (`written_commands`):
the executable stands below a directory named `external-tools` and is
identified from that component, and absolute arguments stand in the working
directory or below it. The ADR 0057 terminal path keeps its default. It preserves
operation/mutation/input/issue order, named address spaces and half-open
ranges. It does no file, process or Git access and makes no semantic verdict.
A malformed format, unsupported version or absent report is
`PREDECESSOR_REPORT_INVALID` at this format boundary; the process runner owns
the contract's classification of an absent report as a process/environment
failure. In particular, `AB_FORMAT_CONFIGURATION_INVALID` or
`capability.readiness.runtime-dependency-blocked` appearing only on stderr
does not create a report or a typed rejection. Stderr issues, when captured,
stay separate and cannot satisfy a written report's `error` requirement.

### Comparison and attribution

Outputs are compared in the output file's offset space: size, every byte and
SHA-256. When the sizes differ, the bytes beyond the shorter output count as
different. Differences are reported as half-open ranges `[start,
endExclusive)` with the byte count, the JCS SHA-256 of the complete range list
and at most the first 32 ranges. Differences between versions in operations,
issue codes, resolved map id or capability fingerprint are recorded as
information beside the byte result; they never pass or fail a scenario or
route on their own and are never normalized.

Every declared difference and every approved correction row is explained
range by range with one of four mechanisms: `writes-different-bytes`,
`stopped-write-preserved-bytes` (the candidate no longer writes a range, which
keeps its base or reference bytes), `precursor-carried` (a change that enters
through the Standard Merge precursor) and `derived-field` (a CRC or similar
field that changes with the content it covers). Each attribution states
whether its cause is `supported-by-cited-evidence`, with the evidence, or
`not-independently-verified`; an unverified cause accepts only the exact
bytes, never a wider range or a pattern. Per-side safety is a separate check,
and the union of both sides' write ranges is not an attribution.

**Comparison host and the TPFW intermediate (chosen 2026-12-10; updated
2026-12-20).** On 2026-12-10 the V2 comparison borrowed the IC rule's TPFW
naming through a test-only wrapper, `V2ComparisonFirmwareSource`, and all other
bytes were compared exactly. Item 53 (commit `49bd20803`, 2026-12-15) retired
the V2 built-in profile path. It removed the wrapper and its guard test,
`V2ComparisonTpFirmwareNamingBorrowTests`. Comparison hosts created by
`BuiltInFirmwareComparisonTestSupport.CreateHostAsync` now load the IC-file
catalog only, so nothing is borrowed. The TPFW naming comes from the IC rule's
own declaration, and the current Application refuses a Normal AB build without
that naming. The comparison adds no normalization. TPFW name correctness is
owned by `TpFirmwareNamesSharePrimaryTokensAndOneLocalInstantAsync`.

## Validation

The `owner-list` projection admits no empty `scenarios` or `routes`, even when
the counts and deterministic digest have been recomputed to agree. Its existing
`_check_list_input` checks the recorded rolling gate against `rolling_gate`
and refuses a clear gate containing an invalid or undeclared non-equal unit.
Historical summaries and top-level results must agree with `v0916_summary`
and `v0916_result`; a consistent result has no failures, and other results
must carry failures. Admission failures are `PREDECESSOR_REPORT_INVALID` and
produce no owner list. These checks do not rerun execution or grant release
authority, and do not substitute for full report schema validation.

The schemas hold every rule that can be decided inside one document, including
the conditional ones: a formal report needs both settings files absent; a
clear gate needs no failure, no pending gap, no `invalid` scenario, a
declaration entry for every scenario that is not `equal`, and, for a formal
report, a declaration digest; each outcome and proof kind needs the side
results, comparison and disposition that define it; a side that produced an
output has only zero exit codes, unchanged inputs, no `error` issue and no
process-failure code at any severity; every process of a rejected side
finished without a timeout and wrote a report, and the report carries an
`error` issue and no process-failure code; a precursor
comparison needs both precursor identities; each declaration entry kind needs
its expected outcomes, output or precursor differences with their
attributions, known issue or withdrawal. The repository validates the schemas
and these relations with its Draft 2020-12 engine (JsonSchema.Net) in the .NET
contract tests, including a counterexample for each relation.

Everything that spans documents belongs to the comparator's single semantic
validator (P-2), which fails closed:

- report and source: candidate commit and tree, baseline tag object and
  peeled commit, the contracts', ledger's and declaration's digests at the
  release source, and the comparator script digest;
- coverage: the partition, completeness and monotonicity against the
  baseline tag's ledger, the `notCovered` list and the counts;
- declaration, ledger and report: every entry's scenarios exist; every
  outcome that is not `equal` and every coverage change matches exactly one
  entry, reproduced exactly (output and precursor sizes and hashes, each
  scope's complete computed range list, byte count and range-list digest,
  stages, issue codes), with every attribution covering exactly its scope's
  ranges; the report's ranges are the first 32 of that complete list; ids are
  unique; each id is in the CHANGELOG section;
- inside a report where a schema cannot compare values: equal outputs for
  `equal`, sorted disjoint ranges whose lengths sum to the byte count, the
  range-list digest, and `rangesTruncated` exactly when there are more than
  32 ranges;
- the v0.9.16 1.x mode: the amendment's plan binding, the plan's 64 routes,
  each route's proof kind from the plan and the amendment, and each row
  reproduced exactly.

The `owner-list` projection in `scripts/predecessor_report_reader.py`
validates a saved comparison report against its schema with `jsonschema`
(Draft 2020-12). Report reader v1 (`read_cli_report`) reads CLI reports and does
not use it. The
pinned dev dependency `jsonschema==4.25.1` is declared in
`tools/crc-worker/pyproject.toml`, and CI installs it through the `[dev]` extra
in the repository-script jobs. Cross-document semantic validation, including
the published release inventory checks, remains in
`scripts/predecessor_validation.py`; the comparator does not implement a
hand-written schema subset for reports. The published release inventory is an
observed deviation: `published_inventory_failures` checks it by hand against
the rules of its schema. This change does not replace that check.

## Canonical digests

JSON-derived digests use the RFC 8785 JCS rules of the ADR 0057 parity
contract and its existing implementation (`canonical_json_sha256`).
`rangeListSha256` is the JCS SHA-256 of the complete list of differing ranges
in ascending order. Ledger, declaration, amendment and contract identities are
SHA-256 values of the raw file bytes.

deterministicSha256 is the RFC 8785 SHA-256 of the report after removing only the members listed below. All other members, values and array order are retained. Excluded members remain required and validated run evidence; exclusion does not relax any execution or report check.

The exact excluded JSON pointer patterns (`*` selects each array member) are
also declared by `comparison.deterministicDigestExcludedPaths` in
`predecessor-comparison-v1.json`:

- `/deterministicSha256`
- `/environment/temporaryRootLength`
- `/scenarios/*/baseline/processes/*/stdoutSha256`
- `/scenarios/*/baseline/processes/*/stderrSha256`
- `/scenarios/*/baseline/processes/*/report/size`
- `/scenarios/*/baseline/processes/*/report/sha256`
- `/scenarios/*/candidate/processes/*/stdoutSha256`
- `/scenarios/*/candidate/processes/*/stderrSha256`
- `/scenarios/*/candidate/processes/*/report/size`
- `/scenarios/*/candidate/processes/*/report/sha256`
- `/routes/*/baseline/processes/*/stdoutSha256`
- `/routes/*/baseline/processes/*/stderrSha256`
- `/routes/*/baseline/processes/*/report/size`
- `/routes/*/baseline/processes/*/report/sha256`
- `/routes/*/candidate/processes/*/stdoutSha256`
- `/routes/*/candidate/processes/*/stderrSha256`
- `/routes/*/candidate/processes/*/report/size`
- `/routes/*/candidate/processes/*/report/sha256`
- `/gate/failures/*/detail`
- `/failures/*/detail`
- `/publishedInventory/rawSha256`

Null sides and null process reports remain null. Report presence, reader version,
unknown members, stage, exit code, timeout, input custody, issues, settings
hashes, executor identity, output and precursor hashes, ranges, informational
values, inventory facts, gate and result are retained. No general removal by
member name is permitted.

## Interface status

| Interface | Status | Until it is in effect |
| --- | --- | --- |
| declaration schema | in effect (R35-02) | — |
| report schema | in effect (R35-02) | — |
| report reader | in effect (R35-01) | — |
| compiler-host pinning | in effect (board decision 79; decisions 275 and 277 approve the runtime property for all comparator-built programs only) | runtime preflight and embedded PDB verification |
| v0.9.16 baseline executor | in effect through the amendment binding to v2 (board decisions 63 and 79) | exact source, recipe, lock rewrites and closure pins |

A formal run requested while any of these is not in effect fails with
`PREDECESSOR_CONTRACT_PENDING`.
