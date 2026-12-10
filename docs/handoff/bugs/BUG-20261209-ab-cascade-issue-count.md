# BUG-20261209-ab-cascade-issue-count: One AB cascade mismatch has three presentation counts

Status: repeat6 follow-up implemented locally; final verification pending
Severity: P2
Found: 2026-12-09, primary Codex runtime, on `feature/1.3.0/ui-repeat6` at `005a9dcf08cf875e33c3df2102084c3726bd3a93`
Owner: primary Codex runtime, `feature/1.3.0/ui-repeat6`

Observed: NT51950 AB Code Cascade with TPA IC Count 2 and TPB IC Count 3
has one issue, two output-layout errors and three readiness errors. Its issue
names only TPB, and the layout repeats card sentences and an inspection notice.
Expected: the owner's brief requires one blocking count shared with Issues,
all affected input chips and both languages. The 2026-12-10 01:17/01:22
owner decision supersedes the earlier tooltip choice: blocking reasons appear
once in Issues; input cards show only the Error marker.
Evidence: `nfcui-repeat6-2` compiled successfully; 11 headless cases ran,
6 passed and 5 failed on missing chips or the old count of 2.

## Local admission

- Risk: R1, Presentation display and UiSmoke regression coverage.
- Outcome: one shared issue count and existing location chips across Merge and
  CtrlRAM Replace; legacy General Replace keeps its notice without an Issues list.
  General Merge rejected drafts and Replace rejected References also retain their
  existing notice when there is no current issue publication to count.
  All workflow input cards retain error markers without inline error sentences
  or sentence tooltips.
- Non-goals: firmware bytes, ranges, order, integrity, support, admission,
  protected output-confirmation files and GitHub writes.
- Integration base: `1.3.0`; local commit only on the assigned feature branch.
- Mutable surfaces: the shared output-layout model/publication/presenter,
  Merge/Replace memory publication, AB readiness, existing issue projection and
  formatter, ShellTextResources, related UiSmoke tests, code-size ratchet,
  shared slot-card tooltip/detail visibility and Merge tooltip linkage,
  CHANGELOG and this record. One writer: primary Codex runtime.
- Existing semantic owners: `IssueListModel.ErrorCount` supplies the list count;
  `MergeIssueProjection.PublishFindings` deduplicates AB issues;
  `MergeIssueText` supplies existing `IssueListItem.LocationChips`;
  slot `InputAuthoringIssues` and `InputIssueStatus.SelectionReadiness.IssueCode`
  retain producer-owned affected-input evidence.
- Searched: `rg -n 'BlockingIssueCount|BlockingIssues|InputErrorCount|InputErrors|Blocked by|input issue|AffectedInputs|AffectedInput|AB_TP_TOPOLOGY_MISMATCH|OutputLayoutErrorText'`
  in Presentation, Application and UiSmoke; then `PublishFindings`, `Issues.Model`,
  `OutputLayout.Publish`, `SelectionReadiness` and `IssueCode` in their owners.
  Also read `docs/architecture/concept-owners.md`.
- Disposition: reuse the list count and location chips; extend their existing
  publication/formatter; reject the duplicate output-layout issue de-duplication.
  Reuse the shared `FirmwareSlotCard`; retain its existing tooltip for non-error
  states and remove the tooltip entirely while an input error is displayed.
- Searched: `rg -n 'ToolTip|SemanticStateText|OutputLayoutErrorText|IsSemanticStateError|SemanticStateLabel'`
  in slot-card Views/ViewModels; `rg -n 'IsIssueListed|SetServiceEnabled|GetServiceEnabled'`
  in Views/Behaviors; `rg -n 'ErrorCount|OccurrenceCount|LocationChips|affectedInputs|FormatBlockedByInputIssues|GetAbMergeReadinessStatus'`
  in issue models/projection/text resources. No second count, location or tooltip implementation.
- Gates: queued rx-narrow locked restore, whitespace check, build and prescribed
  headless filters; Python code-size tests and measured baseline validation;
  scoped local diff review. No release or firmware Golden claim.
- Duplication: copies added 0; copies removed 1 (slot-based issue de-duplication).

## Verification observations

- `nfcui-repeat6b-1`: locked restore, whitespace and build passed. The broad
  filter logged 199 passed and 3 failed tests before its 10-minute limit.
  It exposed a premature AB count
  publication and incorrect WIP assumptions about General's absent issue list.
  One additional test timed out waiting for history startup.
- `nfcui-repeat6b-2`: whitespace and build passed; 38 tests completed,
  36 passed and 2 failed. All AB cascade, AB issue localization and Standard
  tooltip regressions passed. Both failures were test assumptions that a rejected
  Replace Reference necessarily has a list/issue card; those assumptions were
  corrected, preserving the existing no-list fallback.
- `nfcui-repeat6b-3`: whitespace (27 C# files) and build passed. Before the
  35-minute test limit, the log recorded 547 passed and 20 failed tests. Nineteen
  failures timed out in `ReportControlTestHost.AwaitHistoryReadyAsync`, before
  the test behavior; one external processor failed output-stream draining.
  These failures are outside the changed display path; their underlying cause
  and pre-existing status are not established. This is not a full passing run.
  All four cascade captures, both no-list Replace modes, singular/plural panel
  checks and the CtrlRAM error-tooltip language round trip passed on this build.
- `nfcui-repeat6b-4`: unchanged build; smaller filter covering all changed test
  classes, the earlier failing paths and FirmwareInspectionSlotTests. Completed
  418 tests: 416 passed, 2 failed. Both failures timed out before test behavior
  in `ReportControlTestHost.AwaitHistoryReadyAsync`:
  `CtrlRamIssueTests.CapturePreCompilationShortActiveRecord(chinese: true)` and
  `MergeOutputLayoutRenderTests.RenderProductionMergeReviewMatrix(state: general,
  width: 1280, dark: true, chinese: true)`. The external processor case passed.
  Four allowed queue runs are exhausted; no fifth run or timeout change was made.
  Logs: `<test area>/ui-repeat6/nfcui-repeat6b-{1,2,3,4}-UiSmoke.txt`.
- Light gates: `python -m pytest tests/scripts/test_code_size_policy.py -q`
  passed all 36 tests; `validate_code_size_policy(Path('.'))` returned `[]`.
  Touched hotspots: Merge 2,094 (baseline reduced from 2,095), Replace 2,217,
  ShellTextResources 3,088. FirmwareSlotViewModel remains 579 nonblank lines.

## Scoped review

The primary runtime reviewed the complete candidate diff against `005a9dcf0`:
the list remains the count owner, producer-owned slot evidence supplies the
existing location chips, and the shared slot card retains its tooltip and
automation wording. The FirmwareSlotViewModel edit is one expression. No second
counting, location rendering or tooltip mechanism was introduced. Memory geometry,
sizes and no-list feedback retain their existing owners. Protected confirmation
files are unchanged. No production correctness finding remains in this scope;
the startup failures remain unresolved verification findings, with no claim
that they are pre-existing or caused by machine load.

Resolution: display implementation is complete and locally reviewed; the two
startup timeouts prevent a full passing verification claim. The host must resolve
or classify those failures and finish the prescribed broad filter before
integration. No firmware bytes, ranges, order, integrity or support declarations
changed. No integration or publication claim.


## Repeat6 follow-up admission (2026-12-10)

- Risk: R1; primary Codex runtime is the only writer. No Application, firmware,
  protected confirmation, GitHub or publication changes.
- Reuse: shared `FirmwareSlotCard` owns marker rendering; `MergeIssueProjection.Publish`
  owns displayed Issues rows; `IssueListModel.ErrorCount` owns their shared count.
  `ReplaceReadinessStatus` reuses `FormatBlockedByInputIssues`.
- Extend-owner: omit a standalone `ExecutionNotAdmitted` row only when a typed
  blocking input occurrence already explains it. Preserve the original snapshot
  and preserve the generic row without a specific input error.
- Reject-duplicate: remove #873's shown-status sentence replay helpers, AB replay
  loop and localized sentence lookup. Retain the existing readiness state path
  and read affected-slot evidence from the current authoring session.
- Searched: `git grep -n -E 'ApplyShownInputSlotStatus|RelocalizeSelectionReadiness|ApplySelectionReadiness|GetDpInputSelectionReadinessDetail|ApplyAbMergeReadiness|AuthoringCompilationIssues.Count|CountSlotErrors' v1.2.1 -- src`.
  The removed helpers and `CountSlotErrors` are absent from v1.2.1. Existing
  `ApplyAbMergeReadiness`, the Blocked branch and authoring-issue replay remain;
  only their 1.3.0 additions are removed.
- Searched: `git grep -n -E 'cannot run|ExecutionNotAdmitted|CompositionIssueBlockerDetail'`
  in Presentation and Application; `CapabilityBlockerText` identifies the resource
  key and `MergeIssueProjection.Publish` is reused for every Issues host.
- Searched: `git grep -n -E 'ActualLength|ExpectedOuterLengths|input.source-view.incomplete'`
  in Presentation; inspected `ShellTextResources.InputIssues.GetInputIssueHelp`
  and the Application/Infrastructure CtrlRAM inspection producers.
- Item 26 blocker: its pre-compilation finding exposes only `DiagnosticEvidence.ActualLength`
  (225,281 bytes); `RequiredEndExclusive` is null and `InputSlotStatus` is null.
  Accepted exact lengths (225,280 / 262,144 bytes) exist only in the English
  `CompositionIssue.Message`, not a typed accepted-length collection available
  to Presentation. `InputDiagnosticEvidence` has no expected-length field.
  Per the brief, length facts are deferred: no message parsing, duplicated
  profile lookup or Application change. The headless case records this gap and
  checks localized visible Base/Output feedback.
- Duplication: copies added 0; copies removed 2 total versus `005a9dcf0`
  (slot-based issue deduplication; shown-status sentence replay). No second byte
  facts formatter was added.
- Verification: pending the prescribed queued filter and Python code-size tests.
