# BUG-20261209-ab-cascade-issue-count: One AB cascade mismatch has three presentation counts

Status: repeat6 follow-up changed locally; accepted-length evidence and verification remain blocked
Severity: P2
Found: 2026-12-09, primary Codex runtime, on `feature/1.3.0/ui-repeat6` at `005a9dcf08cf875e33c3df2102084c3726bd3a93`
Owner: primary Codex runtime, `feature/1.3.0/ui-repeat6`

Observed: NT51950 AB Code Cascade with TPA IC Count 2 and TPB IC Count 3
has one issue, two output-layout errors and three readiness errors. Its issue
names only TPB, and the layout repeats card sentences and an inspection notice.
Expected: the owner's brief requires one blocking count shared with Issues,
all affected input chips and both languages. The 2026-12-10 01:17/01:22
owner decision supersedes the earlier tooltip choice: blocking reasons appear
once in Issues; input cards whose error Issues lists show only the Error marker.
Evidence: `nfcui-repeat6-2` compiled successfully; 11 headless cases ran,
6 passed and 5 failed on missing chips or the old count of 2.

## Local admission

- Risk: R1, Presentation display and UiSmoke regression coverage.
- Outcome: one shared issue count and existing location chips across Merge and
  CtrlRAM Replace; legacy General Replace keeps its notice without an Issues list.
  General Merge rejected drafts and Replace rejected References also retain their
  existing notice when there is no current issue publication to count.
  Input cards whose error Issues lists retain error markers without inline
  error sentences or sentence tooltips. Other error cards keep their reason.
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

## Prior scoped review (82a3710e3)

The primary runtime reviewed the complete candidate diff against `005a9dcf0`:
the list remains the count owner, producer-owned slot evidence supplies the
existing location chips, and the shared slot card retains its tooltip and
automation wording. The FirmwareSlotViewModel edit is one expression. No second
counting, location rendering or tooltip mechanism was introduced. Memory geometry,
sizes and no-list feedback retain their existing owners. Protected confirmation
files are unchanged. No production correctness finding remains in this scope;
the startup failures remain unresolved verification findings, with no claim
that they are pre-existing or caused by machine load.

Prior resolution: display implementation is complete and locally reviewed; the two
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
- Reject-duplicate: remove #873's shown-status sentence replay helpers and localized
  sentence lookup. Restore the pre-1.3.0 AB loop's `ApplyInputSlotInspection` call.
  Retain the existing readiness state path
  and read affected-slot evidence from the current authoring session.
- Searched: `git grep -n -E 'ApplyShownInputSlotStatus|RelocalizeSelectionReadiness|ApplySelectionReadiness|GetDpInputSelectionReadinessDetail|ApplyAbMergeReadiness|AuthoringCompilationIssues.Count|CountSlotErrors' v1.2.1 -- src`.
  The removed helpers and `CountSlotErrors` are absent from v1.2.1. Existing
  `ApplyAbMergeReadiness`, including its blocked-status loop, the Blocked branch
  and authoring-issue replay remain; only their 1.3.0 additions are removed.
  The resumed review caught and corrected the WIP's deletion of that legacy loop.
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
- Verification: see the resumed-run record below. No complete UiSmoke pass.

## Resumed-run verification (2026-12-10)

- `nfcui-repeat6c-2`: queue line 4615; whitespace passed (29 C# files).
  Build failed on unused `Application.Metadata` import after the WIP removed
  the AB blocked-status loop. No tests ran.
- `nfcui-repeat6c-3`: queue line 4618; whitespace passed (29 C# files).
  Build reached UiSmoke and failed on IDE0008, IDE0048, IDE0061 and CA1861
  in the new tests. These WIP analyzer failures were corrected locally.
  No tests ran.
- `nfcui-repeat6c-4`: queue line 4624; whitespace and build passed.
  The exact prescribed filter plus `StandardMergeMinimumCommonFwTests` logged
  **243 passed and 6 failed completed cases** before the 15-minute test limit
  stopped the process (test exit 124). This is an incomplete run, with no final
  discovery/completion summary. All six failures timed out in
  `ReportControlTestHost.AwaitHistoryReadyAsync` before their test behavior:
  - `MemoryCoverageLegendTests.Nt51950CtrlRamRetainsSectionOverviewAndDistinctReplacementBins`
  - `MergeOutputLayoutRenderTests.RenderProductionMergeReviewMatrix(expanded, 960, true, true)`
  - `StandardMemoryLayoutControlTests.LoadedStandardRowsRetainDetailsAndInputs(980, 640, true, false)`
  - `FirmwareSlotPersistenceControlTests.StructuredReplaceCardsUseTheSameInputColumn(true)`
  - `CtrlRamCascadeMemoryLayoutTests.CascadeInputsProduceCompleteDiffLayoutAndRetainBuildReadiness(NT51950)`
  - `ReplaceOutputLayoutRenderTests.RenderProductionReplaceReviewMatrix(ctrlram-waiting, 1280, false, false)`
- The AB cascade capture, item-26 evidence/localization tests, unreadable-VN
  regressions and both specifically named prior startup-timeout cases have no
  completed result in this run. They remain unverified on the final source.
  The two Standard Merge marker/language tests passed on the c-4 source.
- All three allowed slots were consumed. No fourth run, startup timeout change,
  or temporary serial `xunit.runner.json` setting was used.
- Logs: `<test area>/ui-repeat6/nfcui-repeat6c-{2,3,4}-{build,format,UiSmoke}.txt`
  (UiSmoke logs exist only for c-4). The wrapper itself returns zero even when
  its printed build/test result fails; the results above use those inner results.
- After c-4, the v1.2.1 comparison restored the legacy AB blocked-status loop
  and its required Metadata import. The three nearby argument/collection
  declarations were rewrapped without changing behavior, preserving the lower
  hotspot baseline. The issue-host regression now checks the rendered marker
  instead of requiring hidden card state to copy the Issues sentence. These
  final edits have no queued C# build/test result.
- Final light gates: `python -m pytest tests/scripts/test_code_size_policy.py -q`
  passed **36/36** in 31.62 seconds after the final code/baseline changes.
  `validate_code_size_policy(Path('.'))` returned `[]`.
  Final measured nonblank lines/baselines: Merge **2,081** (baseline 2,095
  at `005a9dcf0`, 2,085 in the resumed WIP), Replace **2,217** (unchanged),
  ShellTextResources **3,087** (was 3,088), WorkflowSession **2,794** (was 2,796).
  FirmwareSlotViewModel remains **579**. No baseline increased.

The c-4 command (local runner path redacted) was:

```powershell
pwsh -NoProfile -File '<host runners>/rx-narrow.ps1' -Name ui-repeat6 -Build -WorkTree -Spec 'UiSmoke=FullyQualifiedName~AbMergeBlockingIssueCaptureTests|FullyQualifiedName~MergeIssueHostTests|FullyQualifiedName~OutputLayout|FullyQualifiedName~FirmwareInspectionSlotTests|FullyQualifiedName~ShellViewModelTests.FirmwareSlots|FullyQualifiedName~ShellViewModelTests.FirmwareInspection|FullyQualifiedName~Replace|FullyQualifiedName~MemoryLayout|FullyQualifiedName~CtrlRamIssue|FullyQualifiedName~StandardMergeMinimumCommonFwTests' -Tag nfcui-repeat6c-4 -Minutes 15
```

## Delete after the 1.3.0 release

The blocked-status loop inside `ApplyAbMergeReadiness` already exists in
`v1.2.1` and is retained with its original `ApplyInputSlotInspection` call.
Reassess its necessity after the release; this change does not authorize its
deletion. `GetDpInputSelectionReadinessDetail` and authoring-issue replay also
predate 1.3.0 and still serve readiness/localization. No unused legacy method
was deleted.

## Final scoped review

Primary-runtime source review only; this is not an independent integration
review. `IssueListModel.ErrorCount` remains the count owner, and
`MergeIssueProjection.Publish` suppresses only a generic standalone
`ExecutionNotAdmitted` row when an error occurrence already carries typed input
detail. The snapshot and Build decision are unchanged. Existing session
readiness supplies affected-input chips. The shared card uses the existing localized Error label. It hides error detail
and the error tooltip only when Issues lists that input, and it retains
firmware facts and non-error tooltips.

The removed #873 helpers (`ApplyShownInputSlotStatus`,
`RelocalizeSelectionReadiness`, extracted `ApplySelectionReadiness`), sentence
lookup and replay override are absent in v1.2.1; the older method/branch/loop
remain. `CountSlotErrors`, also absent in v1.2.1, is replaced by the existing
Issues count. The `FirmwareSlotViewModel` production edit remains one expression.
Application and protected confirmation paths have no diff. Firmware bytes,
ranges, order, integrity and support declarations are unchanged.

Item 26 remains `blocked-evidence`: the reference-length refusal formats
accepted exact lengths only into `CompositionIssue.Message`; the adapter
projects `InputDiagnosticEvidence` with actual length and no required end.
There is no typed accepted-length collection in this pre-compilation finding.
No message parser, second byte-facts formatter, profile lookup or Application
change was added. A future authorized owner change must carry accepted lengths
through that evidence before Presentation can reuse the short-input formatter.

Integration remains blocked by incomplete UiSmoke evidence and the missing
item-26 facts. No integration, publication or firmware parity claim.

## Final changed files

`ViewModels/` and `Views/` are under
`src/NvtFwCombiner.Presentation.Avalonia/`; `UiSmoke/` is under
`tests/NvtFwCombiner.UiSmoke.Tests/`.

| File | Change |
| --- | --- |
| `CHANGELOG.md` | Replace repeated card-sentence wording with markers, shared counts and localized invalid-Base feedback. |
| This bug record | Public path placeholders, admission, blocked evidence, review and actual run outcomes. |
| `scripts/code_size_policy.py` | Lower measured Merge, ShellTextResources and WorkflowSession hotspot baselines. |
| `ViewModels/FirmwareSlotViewModel.SemanticState.cs` | Use the localized Error label for every error marker. |
| `ViewModels/MergeIssuePresentationViewModel.cs` | Publish current AB findings and session-owned affected-input chips. |
| `ViewModels/MergeIssueProjection.cs` | Share chips and omit redundant generic refusal when a typed input error explains it. |
| `ViewModels/MergeIssueText.cs` | Reuse existing location chips for all affected AB inputs. |
| `ViewModels/MergePresentationViewModel.AbMergeAuthoring.cs` | Keep the legacy loop with its original inspection call; rewrap adjacent calls. |
| `ViewModels/MergePresentationViewModel.Memory.cs` | Publish the current Issues model to the output layout. |
| `ViewModels/MergePresentationViewModel.State.cs` | Reuse Issues error count in AB readiness. |
| `ViewModels/OutputLayoutPanelModel.cs` | Count listed errors once and suppress the blocked notice of a listed input. |
| `ViewModels/OutputLayoutPresentationViewModel.cs` | Pass only unlisted input errors and the listed count. |
| `ViewModels/ReplaceOutputLayoutProjection.cs` | Pass the listed count into the Replace panel. |
| `ViewModels/ReplacePresentationViewModel.Execution.cs` | Reuse the shared blocking count in Replace readiness. |
| `ViewModels/ReplacePresentationViewModel.Memory.cs` | Refresh Issues before publishing Replace layout. |
| `ViewModels/ShellTextResources.DynamicText.cs` | Remove #873 sentence lookup; accept shared long AB count. |
| `ViewModels/ShellTextResources.MemoryLayout.cs` | Own the bilingual singular/plural blocking-count wording. |
| `ViewModels/WorkflowSessionPresentationViewModel.cs` | Remove #873 sentence-writer replay override; retain existing localization. |
| `Views/FirmwareSlotCard.Display.cs` | Localized Error label and no error tooltip; preserve other states' tooltip. |
| `Views/OutputLayoutPanelPresenter.Notice.cs` | Show the input errors that the host passes; the host leaves listed ones out. |
| `Views/OutputLayoutPanelPresenter.cs` | Render the localized shared blocking count. |
| `UiSmoke/AbMergeBlockingIssueCaptureTests.cs` | Add cascade count/marker checks across language changes. |
| `UiSmoke/CtrlRamIssueTests.BaseLengthAndUnreadable.cs` | Item-26 evidence/localization and one unreadable-VN cause regressions. |
| `UiSmoke/CtrlRamIssueTests.Capture.cs` | Check CtrlRAM marker and shared count after language changes. |
| `UiSmoke/FirmwareSlotCardAssertions.cs` | Shared actual-card marker, hidden-detail and hover/tooltip assertions. |
| `UiSmoke/MergeIssueHostTests.AbMerge.cs` | One AB count, affected chips and rendered-marker assertions. |
| `UiSmoke/MergeIssueHostTests.Locations.cs` | Preserve rejected General draft notice without an Issues publication. |
| `UiSmoke/MergeOutputLayoutInspectionTests.cs` | Standard error marker and shared count after language changes. |
| `UiSmoke/OutputLayoutPanelSnapshotTests.cs` | Shared count, no repeated reasons, bilingual singular/plural and geometry retention. |
| `UiSmoke/ReplaceOutputLayoutPageTests.cs` | Retain no-list rejected-Reference notice across language changes. |
| `UiSmoke/StandardMergeMinimumCommonFwTests.cs` | Check marker without inline error detail or tooltip across languages. |

## 2026-12-10 review follow-up (impl4)

The owner's repeat6 review identified three remaining publication/count gaps
and requested a simpler tooltip implementation. Work is local above
`1207d0d19dc6254895dbeb91ebb12e32d769f0c4`; the temporary capture file stays unchanged.

- P1: Standard Merge NT51925 Common FW 0.9.9 has a compiler refusal but no
  Issues publication. Extend `MergeIssuePresentationViewModel.Refresh` through
  the existing `PublishFindings` owner for Standard and AB Merge. Related raw
  CtrlRAM compilation refusals require upstream typed findings; see
  `BUG-20261210-ctrlram-raw-compilation-reasons.md`. An exploratory fixture did
  not reproduce a CtrlRAM minimum-version refusal and was removed.
- P1: Standard Merge readiness asks for BIN files despite a current input
  error. Reuse `IssueListModel.ErrorCount` and
  `ShellTextResources.FormatBlockedByInputIssues`, as Replace already does.
- P2: Shared output-layout withdrawal replaces the published count with 1.
  Retain the existing Issues model and count while dropping geometry and the
  repeated withdrawal notice. This also covers AB withdrawal consumers.
- P3: Remove tooltip caching/mutation from the shared card's code-behind.
  Its existing tooltip panel hides content through the requested error-state
  binding. Regression assertions inspect hidden content and visible sentences.

All changes reuse Presentation owners. No firmware bytes, ranges, integrity,
support, naming, Application or Infrastructure contracts change. Owner search
and local admission are in the impl4 run record. No GitHub write is authorized.
Duplication: copies added 0; copies removed 1 (imperative tooltip suppression).

Pre-fix evidence: queued run 1 passed formatting but stopped at one nullable
compile error in a new assertion (0 tests executed). After correcting it,
queued run 2 passed format/build and executed 12 tests: 0 passed, 12 failed.
Failures exposed absent Standard Issues, old readiness text, withdrawal count
presentation and the cleared tooltip. The two-unreadable-input assertion was
subsequently corrected to count grouped occurrences rather than rows.
Final verification and exact-head review are recorded in the impl4 run report.

Queued run 3 passed format/build, then completed 804 tests: 773 passed and 31
failed. The four Standard single-input cases, both Standard minimum-version
cases and all four unreadable CtrlRAM cases passed. Twelve failures were at
the known history-startup wait. Fifteen of sixteen required captures were
written; Standard minimum dark/English timed out at startup. Remaining failures
included stale count/notice assertions, the removed exploratory fixture, an
AB readiness wording change now reverted, and the separately recorded internal
health drift. Visual inspection subsequently traced the Chinese Base-length
failure to findings publication order, now locally corrected with the existing
per-slot pending filter; see `BUG-20261210-ctrlram-findings-publication-order.md`.
Its assertion also prints matched strings. These post-run corrections are not
yet executed. No fourth slot is authorized by the original three-slot brief.

## 2026-12-10 PR 887 review fix

The review found that the change hid reasons that Issues does not list.

- A card hides its reason and error tooltip only when Issues lists an error
  for that input. CtrlRAM Replace marks listed cards through the same
  `MergeIssuePresentationViewModel` path as Merge.
- The output layout leaves out only listed input errors. Its error count is
  the Issues error count plus one per unlisted input error. The blocked notice
  is hidden only when Issues lists the blocked input.
- General Merge passes no Issues model to its output layout, as on 1.3.0.
- Lines joined only to lower the code-size count are restored to the normal
  format. The hotspot baselines are the honest counts, at or below 1.3.0.
