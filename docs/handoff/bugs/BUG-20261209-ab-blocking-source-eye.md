# BUG-20261209-ab-blocking-source-eye: AB blocking presentation and source navigation

Status: N-27 source navigation completed and verified locally on 2026-12-16; earlier dated evidence is retained below.
Severity: P2
Found: 2026-12-09
Branch/base: `feature/1.3.0/ui-abissues` at `5f638d632ecfc90bc0b81b8d875aec3e0545d3e7`

## Current change: issue rows and card wording

Owner: Codex, `feature/1.3.0/ui-abissues`

Observed: AB pre-compilation errors block Build but leave Merge Issues empty.
The same raw English diagnostic is repeated on DP, TPA and TPB cards.
The owner authorized localized Error rows and input-specific card wording,
without source ranges or Hex navigation. The untracked eye-button regression
is being rewritten for this scope; `AbMergeBlockingIssueCaptureTests.cs` stays unchanged.

### Local admission

- Risk: R1; Presentation projection/localization and UiSmoke only.
- Outcome: publish each existing blocking issue once, localize both languages,
  name an associated input, and withdraw rows on input/context changes.
- Non-goals: Application, Domain, Profiles, severity/codes, Build admission,
  firmware bytes/ranges/order/integrity/support, and source navigation.
- Implementation owner: primary Codex runtime; one writer for the affected
  ViewModels, the AB host regression, the existing count-card assertion,
  this record and the CHANGELOG entry. No commit, push or GitHub writes.
- Existing semantic owners/callers/contracts: Application AB admission produces
  `CompositionIssue`; `FirmwareInspectionSnapshot.AuthoringCompilationIssues`
  retains it; `FirmwareInspectionProjection.ApplyAuthoringIssues` renders cards;
  `MergeIssuePresentationViewModel.Refresh`, `MergeIssueProjection.PublishFindings`
  and `MergeIssueText` own the shared issues presentation.
- searched: `git show 07039b134 --stat` and its first-parent diff;
  `rg ApplyAuthoringIssues|AuthoringCompilationIssues|PublishFindings|CurrentIssueSession`
  in Presentation; AB format admission/resolver/authoring and topology sources;
  `docs/architecture/concept-owners.md`. Result: reuse PR #851's pre-session
  findings path and existing formatter, extend it for the retained issues.
- Disposition: `extend-owner` for shared findings projection/formatting;
  `reuse` for Application decisions and withdrawal lifecycle; `reject-duplicate`
  for a separate issue list, formatter or admission classifier.
- Narrow gate: AB issue host tests, existing count/readiness regression,
  CtrlRAM pre-compilation and shared issue projection tests.
- Evidence limits: owner explicitly prohibits build/test execution in this
  session; the initiating session holds test/queue responsibility. No red/green
  or runtime pass is claimed. Local diff and scoped review precede handoff.

### Local result and scoped review

- Implemented: shared `PublishFindings` accepts and deduplicates the existing
  batch issues, using the existing `MergeIssueText` formatter. Code remains a
  secondary detail; these rows have no Hex locations. The new internal
  `AbMergeIssueText` owns the bilingual sentences. All `ShellTextResources`
  partials and `MergePresentationViewModel.Requirements.cs` are unchanged.
- Card ownership reuses operation IDs and the Application producer's per-input
  `InspectionFindings`; Presentation does not repeat topology or format pair
  assignment rules. Unassigned global issues stay in the central list.
  Non-AB consumers and warning-only publications retain their previous path.
- Covered codes: `firmware-config.chip-count-required`,
  `firmware-config.chip-count-unreadable`, `AB_TP_TOPOLOGY_MISMATCH`,
  `AB_TP_TOPOLOGY_SELECTION_MISMATCH`, `AB_TP_SOURCE_GEOMETRY_INVALID`,
  `AB_FORMAT_MISMATCH`, `AB_FORMAT_NOT_DECLARED`,
  `AB_FORMAT_CONFIGURATION_INVALID`, `AB_FORMAT_PRIMARY_INVALID`,
  `AB_FORMAT_TOPOLOGY_REQUIRED`, `AB_FORMAT_TOPOLOGY_UNEXPECTED`,
  `AB_FORMAT_MAP_UNAVAILABLE`, `AB_FORMAT_INPUT_INVALID`,
  `AB_FORMAT_ROUTE_UNAVAILABLE`, `AB_FORMAT_ROUTE_MISMATCH`, and
  `AB_FORMAT_PUBLICATION_STALE`. Other forwarded compiler refusals receive a
  localized generic sentence and retain their code in the secondary detail.
  `AB_FORMAT_CAPTURE_REQUIRED` belongs to synchronous preparation; the active
  UI uses asynchronous capture. Readiness-only `AB_FORMAT_SESSION_STALE` /
  `AB_FORMAT_CHANGED` and intermediate-delivery errors are outside this path.
- Deterministic host data: use NT51950 Cascade with counts 2/3 for pair
  inequality, and Single with counts 2/2 for topology selection mismatch.
  The host regression checks both languages, input names, visible card text,
  DP exclusion, actual disabled Build, no eye button and corrected-input
  recovery. Separate cases cover mode/IC/slot-clear withdrawal. Pure projection
  cases cover the less common codes and preserve two distinct input owners.
- Duplication: new concept copies added: none; existing concept copies removed:
  none. There is one new AB wording owner, shared by the existing list and card
  renderers. The raw AB pre-compilation card display is removed; the non-AB raw
  display remains unchanged. No styles or animations were removed.
- Scoped `nfc-review` / Polytail: `PASS-WITH-HUMAN-GATE` for static local review
  only; no open P0/P1 findings in the frozen patch. Review caught and corrected
  an initial shared-consumer regression before handoff. Application, Domain,
  Profiles, firmware bytes/ranges/order/integrity/support and Golden evidence
  are unchanged by this patch; no byte-parity run is claimed.
- Checks: `git diff --check` and `git diff --no-index --check -- NUL <file>` for
  the untracked files completed without whitespace errors. The explicit
  `git diff --exit-code` check of the protected files, committed capture test,
  Application, Domain and Profiles returned 0. Build, tests, verifiers and
  `dotnet format` were not run. No heavy slot was taken; no commit, integration,
  publication or GitHub write was performed.
- Frozen source: base HEAD above plus these Git blob IDs (uncommitted patch;
  this is not an independent commit-bound integration review):

| File | Blob |
| --- | --- |
| `AbMergeIssueText.cs` | `8e47f8f80deae982caba8b65771840c63ad79711` |
| `FirmwareInspectionSession.cs` | `24ff5a40fe0fee88f389207388bcb54673ef7d32` |
| `MergeIssuePresentationViewModel.cs` | `39257e54153c31e5b26e27a54bc2062d2c76e4f4` |
| `MergeIssueProjection.cs` | `6f842ef30c4beab6f759a4d7f46906ea9f28fcdc` |
| `MergeIssueText.cs` | `75def5265c6ff962adbe8d889ed5c6bbc9ecc421` |
| `MergeIssueHostTests.AbMerge.cs` | `5755303e0248217f1beffaa19159988a6b068f99` |
| `MergeIssueProjectionTests.AbMerge.cs` | `1b4d7f98f84181ff339ff7fb51465069266723ad` |
| `ShellViewModelTests.AbMergeReadiness.cs` | `6fce9a3d8710e95d7a0b252ca8809e187600217a` |

### Tests for the initiating session

Run in `NvtFwCombiner.UiSmoke.Tests` after obtaining a heavy-work slot and
setting `TEMP`, `TMP` and `TMPDIR` to the declared test area's `temp` child:

- `MergeIssueHostTests.AbMergeBlockingIssuesAreLocalizedAndWithdrawAfterCorrection`
- `MergeIssueHostTests.AbMergeContextChangesWithdrawBlockingIssues`
- `MergeIssueProjectionTests.AbPreCompilationRefusalsShareLocalizedRowsAndCardPlacement`
- `MergeIssueProjectionTests.AbPreCompilationRowsRetainDistinctInputOwners`
- `MergeIssueProjectionTests.NonAbAuthoringIssuesRetainTheirExistingCard`
- `FirmwareInspectionSlotTests.AbTpCountErrorsBlockSlotsAndRecover`
- `MergeIssueHostTests.WarningSlotSelectsItsCurrentOccurrenceWithoutBlockingBuild`
- `CtrlRamIssueTests.PreCompilationListRetainsFindingsAndCapturedHexLifecycle`
- `CtrlRamIssueTests.PreCompilationChangesWithdrawOldResults`
- `MergeIssueProjectionTests.PreCompilationRangesRetainExactOwnerCoordinates`
- `MergeIssueProjectionTests.EmptyAndLegalShortSourcesDoNotAcquireRanges`
- `MergeIssueProjectionTests.PreCompilationCaptureMustMatchTheSnapshot`
- `AbMergeBlockingIssueCaptureTests.CaptureAbMergeBlockingIssue` (unchanged)

Run the applicable C# formatting check there as well. Runtime results and the
required integration review remain gates; this patch is not integration-ready.

## Still open: source ranges and Hex eye button

Owner: PC-NFC
Status: open; outside this change

AB pre-compilation list rows in this change deliberately have no source range
and no Hex/eye button. The later source-navigation change must retain and join
the exact source identity/capture and producer-declared range through publication
and withdrawal. It must not guess a byte range from the diagnostic code.

Historical observation: `ApplyAuthoringIssues` omitted `inspectedStatus`, while
`SetInputInspection` cleared `InputIssueStatus`; the existing Hex resolver joins
by inspected slot ID and current publication. This is a source-navigation gap,
not authority to alter firmware admission. The original untracked regression
expected eight ranged-source eye cases and had not run. Its former expectation
is deferred to PC-NFC; the committed capture regression remains independent.


## N-27 continuation (2026-12-16)

Local base: `44b6aeaf2`, branch `feature/1.3.0/ui-hex-issues`.
Risk: R1. One writer: primary Codex runtime. Local edits only; no Git writes.
Affected authority: Application diagnostic evidence and shared Presentation;
firmware acceptance, codes, output bytes and profiles remain unchanged.

Owner search: `db127b829` introduced `PrimaryFinding` and topology findings;
`AbMergeFormatRuntimeTests.PrecompileLocationsBelongToTheirCapturedInputs`
explicitly covers four ranged errors: `firmware-config.chip-count-required`,
`AB_TP_TOPOLOGY_MISMATCH`, `AB_TP_TOPOLOGY_SELECTION_MISMATCH`, and
`AB_FORMAT_MISMATCH`. No Hex-related H4 list was found in docs or matching
history. These four are normal input mistakes with producer-owned ranges.
The adjacent candidate `firmware-config.chip-count-unreadable` has no reliable
range in its current evaluation and remains the no-eye control. Source-length
errors already use the shared Hex path (PR #859); unavailable configuration,
geometry, route and capture diagnostics have no checked source range.

Disposition: reuse `CompiledInputArtifactInspectionFinding`, `PrimaryFinding`,
`MergeIssueText.Location`, `HexRange` and the existing eye/viewport. Extend
`PublishFindings` to retain exact issue-instance findings on its existing
one-row refusal path; reject a per-code UI branch or second Hex path.
Owned paths: the modified AB admission partials, Infrastructure snapshot forwarding,
shared issue projection/text, presentation callers including configuration reapply,
existing Bootstrap/UI regressions and these bug records.
Narrow gate: affected Bootstrap format admission/precompile and shared issue/Hex
UI tests; affected-project builds with zero warnings; structure-only verifier.
Integration/publication and full Golden validation are outside this local task.

### Local verification and scoped review

- Source: base `44b6aeaf2` plus this uncommitted patch. Changed source/test
  content fingerprint: `f2b4059c9fbd369eb1949ff1e2160d24c1164905fba002db162c94733837e2f3` (SHA-256 over sorted repository-relative
  names, NUL, exact file bytes, NUL). This identifies the locally reviewed patch,
  not a commit or independent integration review.
- Both affected test projects built with `dotnet build <project> --no-restore
  --nologo -v minimal`: zero warnings and errors. Core packages verified offline;
  initial missing restore assets were generated with locked restore using the
  existing NuGet cache. No SDK/tool installation or Core download occurred.
- `dotnet test <Bootstrap project> --no-build --no-restore --filter
  "FullyQualifiedName~AbMergeFormatAdmissionTests|FullyQualifiedName~AbMergeFormatRuntimeTests.Precompile"`:
  54/54 passed, zero skipped (`hexissues-bootstrap-v2.trx`).
- `dotnet test <UiSmoke project> --no-build --no-restore --filter
  "FullyQualifiedName~MergeIssueHostTests.AbMerge|FullyQualifiedName~MergeIssueProjectionTests|FullyQualifiedName~CtrlRamIssueTests.PreCompilation|FullyQualifiedName~IssueHexRangeTests"`:
  87/87 passed, zero skipped (`hexissues-ui-v2.trx`).
- After strengthening the original input-chip assertion and extending the existing
  configuration-reapply regression, UI rebuilt with zero warnings/errors. The
  filter `FullyQualifiedName~MergeIssueHostTests.AbMergeBlockingIssuesAreLocalizedAndWithdrawAfterCorrection|FullyQualifiedName~EventBufferFormatSaveReappliesLoadedAbInputsWithoutFileReload`
  passed 15/15, zero skipped (`hexissues-reapply.trx`): nine repeated host cases
  and six additional settings cases. Total distinct executed cases: 147.
- `python scripts/verify.py --structure-only`: PASS; includes source structure,
  derived checks and scoped Polytail. `git diff --check`: PASS. All heavy work
  held a slot and released it in `finally`; all tests/verifiers pinned the user
  test root's existing temp child. The initial 78-pass/9-fail UI TRX is retained:
  it exposed missing snapshot forwarding and the associated wording regression,
  corrected before the passing run. No check was weakened.
- Review round 1 corrected missing Infrastructure/reapply forwarding; round 2
  found no remaining normal-input correctness issue. Exact issue identity,
  source capture, per-source range, localized labels, no-location control,
  withdrawal, settings recovery and shared CtrlRAM consumers were checked.
  This is primary-runtime scoped review, not an independent integration review.
- Firmware acceptance, rejection codes/order, bytes, CRC, padding, naming,
  support, Profiles, Golden fixtures/expected bytes, locks and pins are unchanged.
  No output-byte parity or full-suite run is claimed.
- Nonempty `src` lines: **+48, -12, net +36**. New concept copies: zero;
  removed concept copies: zero. Existing shared owners were extended; no new
  Hex renderer, UI code classifier, range table or byte scan was added.
- No new user-facing sentence was introduced: existing bilingual ShellText
  resources and the existing localized source-range formatter are reused.
- Local only: no Git write, integration, push, GitHub mutation or publication.

### Reproduction for visual comparison

Use AB Merge with a valid NT51950 input set and valid Event Buffer configuration.
The offsets below describe this declared layout, not a new production lookup.
Keep Backup markers and primary version/complement valid except where stated.

| Code | Normal input condition | Published source range |
| --- | --- | --- |
| `firmware-config.chip-count-required` | One TP Backup Chip_Num is zero. | That TP `[0x36017, 0x36018)` |
| `AB_TP_TOPOLOGY_MISMATCH` | Cascade; TPA count 2 and TPB count 3. | Each TP `[0x36017, 0x36018)` |
| `AB_TP_TOPOLOGY_SELECTION_MISMATCH` | Single selected; both TP counts 2. | Each TP `[0x36017, 0x36018)` |
| `AB_FORMAT_MISMATCH` | Both counts 1; primary format bytes 0x97 and 0x84. | Each TP `[0x2220C, 0x2220D)` |
| `AB_FORMAT_PRIMARY_INVALID` | One TP primary version/complement pair disagrees. | That TP `[0x22200, 0x22201)` and `[0x22201, 0x22202)` |

Expand the issue row and click its existing eye actions. The invalid-primary
case exposes the two actually checked relation fields separately; missing or
unresolved primary structures have no fabricated range. The unreadable-count
control (invalid Backup marker) retains no eye.

### Changed-file summary

| File | Change |
| --- | --- |
| `AbMergeFormatAdmission.cs` | Preserve refusal order while passing the failing primary to diagnostics. |
| `AbMergeFormatAdmission.Locations.cs` | Reuse the primary finding owner for the failed complement relation fields. |
| `BuiltInFirmwareInspection.cs` | Forward precompile slot findings into the inspection snapshot. |
| `MergeIssuePresentationViewModel.cs` | Supply captured snapshots to the existing refusal list path. |
| `MergeIssueProjection.cs` | Join exact issue-instance findings to one refusal row and its eye actions. |
| `MergeIssueText.cs` | Render producer locations through existing bilingual source labels. |
| `MergePresentationViewModel.AbMergeAuthoring.cs` | Retain findings on configuration refusal and clear them on recovery. |
| `AbMergeFormatAdmissionTests.PrimaryDiscovery.cs` | Assert rejected fields and absent locations for unresolved inputs. |
| `AbMergeFormatRuntimeTests.Locations.cs` | Assert forwarding of all four producer-owned locations. |
| `MergeIssueHostTests.AbMerge.cs` | Click real eyes, assert captured locations, retain no-eye and localized recovery controls. |
| `ShellNavigationSystemTests.EventBufferFormat.cs` | Verify captured Hex navigation and withdrawal after configuration reapply. |
| `BUG-20261209-ab-blocking-source-eye.md` | Record N-27 admission, candidates, source identity, checks and review. |
| `BUG-20261216-ab-primary-invalid-range.md` | Record the N-28 defect and verified local resolution. |
