# BUG-20261209-ab-blocking-source-eye: AB blocking presentation and source navigation

Status: partially addressed locally; tests pending in the initiating session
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
