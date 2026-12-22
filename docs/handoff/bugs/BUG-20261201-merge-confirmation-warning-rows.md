# BUG-20261201-merge-confirmation-warning-rows: Merge confirmation omits snapshot warnings

Status: fixed on `feature/1.3.0/ui-confirmrows`; merge pending
Severity: P2
Found: 2026-12-01, Codex primary, lane nfc-ui-confirmrows, at feature/1.3.0/ui-confirmrows@acc593ca91e39c33352ecbd7477d833e5c192868
Where: src/NvtFwCombiner.Presentation.Avalonia/ViewModels/OutputDeliveryConfirmationViewModel.Summary.cs
Observed: WarningCount reads the issue snapshot, but WarningRows returns an empty collection whenever that snapshot is used.
Expected: The Build confirmation shows warning Role and Detail rows from the same snapshot and localized projection as the Merge Issues list, per the lane acceptance criteria.
Evidence: Static inspection of WarningRows and ConfirmationWarningCountMatchesThePublishedList; the existing test explicitly expects an empty collection.
Owner: nfc-ui-confirmrows, feature/1.3.0/ui-confirmrows
Resolution: Corrected through the existing issue projection. Host narrow tests pass (see Host verification). The same commit stops file reveal buttons from reading an underscore in a file name as an access key.

## Host verification

- 2026-12-01, after the lane: the UiSmoke narrow tests (12) and the architecture tests (415) pass on the committed tree.
- `FileRevealActionShowsUnderscoresInFileNames` fails without the style setter and passes with it.
- The two sections below describe the lane before the commit.

## Local admission

- Outcome: Restore snapshot warning rows, occurrence counts, localized text and modal visibility; preserve the existing XAML and no-snapshot behavior.
- Risk: R1, Presentation only. No firmware byte, range, order, integrity, support, Application, schema or public API changes.
- Implementation owner: Codex primary; single writer, no delegation.
- Owned production surfaces: MergeIssueProjection, MergeIssuePresentationViewModel, OutputDeliveryConfirmationViewModel and MainWindowViewModel.Construction. Tests: MergeIssueHostTests.Locations and MergeIssueProjectionTests. Records: this ledger and the requested root report.
- Existing semantic owner and contract: Application supplies CompositionIssueSnapshot occurrences and groups. MergeIssueProjection and MergeIssueText own their localized IssueListModel presentation. MergeIssuePresentationViewModel owns the page's location-name resolver. OutputDeliveryConfirmationViewModel consumes CompositionOutputConfirmationSummary.IssueSnapshot.
- Search evidence: Read the four issue-presentation owners, OutputDeliveryConfirmationViewModel.Summary, the modal warning template, shell construction, and the named host/projection tests. No CodeGraph index exists in this worktree.
- Disposition: reuse the existing snapshot projection, formatter and page location resolver; extend that projection with occurrence warning rows. Reject a Confirmation.Inputs reconstruction or a second message formatter.
- Counting: Keep the Issues list's occurrence count. Expand each warning group's members into separate rows, with each member's location and the group's existing sentence. Errors and informational facts never enter these rows.
- Acceptance/narrow checks: Nonempty rows, count/title equality, Issues sentence and role equality, effective modal visibility, language refresh, grouped multiplicity and severity filtering. Exact classes and remaining host gates are recorded in the root report.
- Local authority: Uncommitted edits only; no Git writes or dotnet commands. Integration, independent review and publication are outside this lane.

## Local static review

- Base: acc593ca91e39c33352ecbd7477d833e5c192868, uncommitted patch on feature/1.3.0/ui-confirmrows.
- Reviewed C# snapshot SHA-256: `ba7c24ce32cf2ee546e606232fa4ba72f350f1891a44c5c89b98df6e9aa3c1dc` (sorted relative paths, NUL, raw bytes, NUL for the eight C# paths above).
- Lenses: Scope/spec, dependency and firmware authority, and behavioral evidence. No open P0/P1 findings in this primary-agent static pass. No new message wording, second semantic producer, firmware mutation, Application change, XAML change or hotspot growth.
- The shell supplies a deferred location-name callback; it is invoked only when a snapshot confirmation is read, after Merge construction. Both consumers use the same group sentence and location formatter.
- Existing snapshot identity, occurrence count/title, modal title visibility and legacy-warning nonduplication assertions remain. Added rendered Role/Detail rows, live language notifications and Standard Merge typed-snapshot grouping/severity coverage.
- Old-code failure: `Assert.NotEmpty(rows)` in `AssertConfirmationWarningRows`, called by `ConfirmationWarningCountMatchesThePublishedList`; the canonical AB warning fixture previously produced zero rows.
- Commands: read-only Git status/diff and line counts; `git diff --check` passed on the final local patch, including the assertion-only refinements. No dotnet, test runner, Git write or background process was executed.
- Local review verdict: PASS-WITH-HUMAN-GATE for this static pass only. Host compilation/analyzers, the listed regression classes, independent review and integration gates remain outstanding. This is not an independent review record or integration-ready claim.
