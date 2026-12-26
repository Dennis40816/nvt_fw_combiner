# Script and report parity

## Dispatch

- Scope covers findings 2, 3 and 9 on `feature/1.3.x/script-report-parity` in
  `<worktrees>/cmdr-parity-scripts`, based on `f61a09b32651`. R2 local edits only.
- Use the modified paths listed by `git diff --name-only` and the four new
  handoff files. Leave output bytes, names, report fields and existing messages intact.
- Read `docs/contracts/saved-composition-rule-v3.md` and `docs/contracts/ui-ports-v1.md`.
  Extend `UserScriptRunPreparation` for saved skips and interpreter decisions.
  Reuse `ProtectedPathGuard` through `LocalFileStore` and share committed paths
  through `CompositionRunResult`.
- Codex (GPT-6) wrote the patch. The independent reviewer inherited the parent
  model with high reasoning effort for application and file safety review.

### 2026-12-26 Local checkpoint

State: local, uncommitted. No build, tests, restore or GitHub actions.

Build settings now names changed scripts and requires a choice. Skipped scripts
stay selectable without an interpreter. Report saves protect the files of the
original run across rule changes and history reopens in this session. After a
restart only the primary output path is available from persisted history.

Static review found a diagnostic order difference. The patch preserves saved
rule order for the first CLI diagnostic and catalog order for execution.
The new two-script regression covers both orders. No P0 or P1 remains from
the first review. Fixed-source review and actual test results remain pending.

Next, in the reserved heavy-work slot, run the following from this worktree
with the existing test area. Stop on missing prerequisites. Check the new
regressions and existing byte, consent, cancellation and report assertions
before integration.

```powershell
$env:NFC_TEST_AREA_ROOT = [Environment]::GetEnvironmentVariable('NFC_TEST_AREA_ROOT', 'User')
$env:TEMP = $env:TMP = $env:TMPDIR = Join-Path $env:NFC_TEST_AREA_ROOT 'temp'
dotnet test tests/NvtFwCombiner.Application.Tests/NvtFwCombiner.Application.Tests.csproj --no-restore --filter "FullyQualifiedName~UserScriptRunPreparationTests|FullyQualifiedName~UserScriptSequenceTests"
dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --no-restore --filter "FullyQualifiedName~SavedRuleCliCommandTests|FullyQualifiedName~GeneralMergeCliCommandTests|FullyQualifiedName~CliReportReceiptTests|FullyQualifiedName~CliReportAtomicWriteTests"
dotnet test tests/NvtFwCombiner.Infrastructure.Tests/NvtFwCombiner.Infrastructure.Tests.csproj --no-restore --filter "FullyQualifiedName~UserScriptRunPreparationTests|FullyQualifiedName~LocalFileStoreTests"
dotnet test tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj --no-restore --filter "FullyQualifiedName~CustomizedMergeScriptRunTests|FullyQualifiedName~GeneralWorkflowTests.ReportSavePreservesTheFilesOfTheOriginalBuild|FullyQualifiedName~RunReportsListTests|FullyQualifiedName~OutputConfirmationTests"
dotnet test tests/NvtFwCombiner.Architecture.Tests/NvtFwCombiner.Architecture.Tests.csproj --no-restore --filter "FullyQualifiedName~UserScriptBoundaryTests|FullyQualifiedName~ReportReloadReuseTests"
```

### 2026-12-26 Review corrections

State: local work on `70bbd57adbd7` for `1.3.x`. R2, Codex (GPT-6), single writer.
The scope covers the session guarantee, report destination checks and messages,
Build settings warnings and script choices, and CLI diagnostic precedence.
No file format, firmware bytes, ranges, order, integrity, support or naming changes.

- `ProtectedPaths|RefersToSameFile|ProtectedPathGuard` — extend-owner for
  `LocalFileStore` and `ProtectedPathGuard`. Reuse the destination check and
  `LocalFileIdentity` for report writes. Leave other destinations unchanged.
- `NotifyReportSaveFailed|ReportSaveFailedDestinationToast` — extend-owner for
  the `ILocalFileStore` failure and its projection through `ReportModal` and
  `ReportPresentationViewModel`. Use the existing toast and both ShellText resources.
- `BlockingScript|HasBlockingMessage|ScriptConsentSummary|RunToggle` — reuse
  `UserScriptBuildChoice` and extend the existing confirmation view and model.
  Exercise the real checkbox with `MergeOutputLayoutTestHost.Press`.
- `FirstChangedScript|RunScriptRuleAsync` — reuse the CLI decision. For a changed
  saved skip, the content warning takes precedence over its missing interpreter.
  The unchanged skip case checks CLI parity. The GUI regression is
  `SavedSkipAllowsBuildWithoutTheInterpreter`.

The Saved Rule 3.0 contract limits local report protection to the session
that built the report. The history format and the provider stream path stay
unchanged. The four local corrections are BUG-20261226-report-linked-source,
BUG-20261226-script-fill-warning, BUG-20261226-report-overwrite-message and
BUG-20261226-pending-script-summary.

The independent Codex review (gpt-6-astra, high) covered the uncommitted
`src`, `tests` and Saved Rule contract diff against `70bbd57adbd7`.
Static Polytail verdict: PASS-WITH-HUMAN-GATE. No open findings in that
scope. `git diff --check` passed. The ten edited source files gained 25
nonblank lines including eight resource lines. No build or test ran.

Next, in the reserved slot, use the test area setup and the Application,
Bootstrap and Infrastructure commands above. Use these expanded UI and
architecture filters for this patch. Confirm the first Space resolves the
choice and clears consent, then check the localized save refusals. Committed
source review and CI remain pending.

```powershell
dotnet test tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj --no-restore --filter "FullyQualifiedName~CustomizedMergeScriptRunTests|FullyQualifiedName~GeneralWorkflowTests.ReportSavePreservesTheFilesOfTheOriginalBuild|FullyQualifiedName~RunReportsListTests|FullyQualifiedName~ReportReviewHistoryTests.ReportNoticesUseLocalizedNamesAndRecovery|FullyQualifiedName~ApprovedNoticeMessageTests.SaveToastKeepsReportAndTechnicalDetail|FullyQualifiedName~OutputConfirmationTests|FullyQualifiedName~BuildSettingsFillByteTests"
dotnet test tests/NvtFwCombiner.Architecture.Tests/NvtFwCombiner.Architecture.Tests.csproj --no-restore --filter "FullyQualifiedName~UserScriptBoundaryTests|FullyQualifiedName~ReportReloadReuseTests|FullyQualifiedName~ConceptOwnerRatchetTests|FullyQualifiedName~LocalUiFileStoresShareOneBoundedPlatformAdapter"
```
