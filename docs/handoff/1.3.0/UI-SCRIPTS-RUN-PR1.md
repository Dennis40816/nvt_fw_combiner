# Customized Merge global scripts: first local slice

State: locally implemented and narrowly verified; not integrated or published.
Base/head: `44b6aeaf2a93f3c8884dd7c91a6b4515c5c4058b`.
Branch: `feature/1.3.0/ui-scripts-run`. No Git write or GitHub mutation was performed.
Owner: primary agent. Runtime/model: inherited session configuration; no model override.

## Admission and ownership

Risk: R2, activation of an existing Application script contract through Presentation.
Authorized outcome: Customized Merge Build runs configured globals only after explicit
consent for that Build. Skip is the second slice. Preview and other workflows do not
acquire script intent. An empty global list retains the old execution path.
N-44 was decided by the owner on 2026-12-16: globals may change output length,
with a warning showing mapping and final lengths and per-Build confirmation before
publication. Cancel or missing confirmation publishes nothing; equal lengths add
no step. The N-44 follow-up below replaces the first slice's fixed-length refusal.

Searched: `UserScript`, `IUserScriptRunPreparation`, `UserScriptSettingsRevision`,
`RequestBuildOutputDeliveryAsync`, `CompositionRunService`, `OutputDelivery`,
`Dialog`, `ScriptExecutionDisabled`, and the concept-owner index.

| Existing owner / typed contract | Disposition and use |
| --- | --- |
| `UserScriptRunPreparation` / `IUserScriptRunPreparation` | reuse: complete missing-hash list and catalog revision; never persist consent |
| `UserScriptCatalog` / interpreter settings repository | reuse: one user-state store, current settings and source verification |
| `OutputDeliveryConfirmationViewModel` / existing modal | extend-owner: identities, risk notice, unchecked per-Build consent; existing focus/cancel/confirmation host |
| `AcceptedCompositionExecutionRequest` | reuse: existing allowed hashes and settings revision |
| `CompositionExecutionExperience` / accepted execution | extend-owner: forward the existing typed intent only for Customized Merge Build |
| `CompositionRunService` / `UserScriptSequence` | reuse: one mapping callback, final validation, audit, cancellation and publication; sequence construction remains in its current owner |
| `GeneralExecutionPlan.InputBindings` | reuse: retain the mapping's original artifact name in script requests, without changing report bindings |
| `UserScriptRunner` / `SystemExternalProcessRunner` | reuse: configured staged host and existing process lifetime; same runner instance serves catalog probes and execution |
| Existing report issue help and progress | extend-owner/reuse: bilingual typed refusal help; existing run lifetime and phases |

Concept copies added: 0. Concept copies removed: 0. No second dialog, settings file,
process runner implementation, planner/executor, publisher, hash validator or range auditor.

## Files

All source paths below are under `src/`.

| File | Change |
| --- | --- |
| Application/Composition/AcceptedSessionCompositionExecution.cs | Forward optional script request and existing ports to the shared run service |
| Application/Composition/CompositionExecutionExperience.cs | Bind the consented revision/hash request and configured host for Build only |
| Application/Composition/CompositionRunService.cs | Internal constructor composes the existing sequence inside its existing owner |
| Application/Composition/CompositionRunService.UserScripts.cs | Refuse resized accepted-session output; forward retained mapping binding names |
| Bootstrap/CompositionHostServices.cs | Expose the same preparation adapter, load current interpreter settings, reuse staged runner |
| Desktop/Program.cs | Supply the preparation port to the desktop graph |
| Presentation.Avalonia/PresentationHostServices.cs | Carry the preparation dependency |
| Presentation.Avalonia/ViewModels/MainWindowViewModel.Construction.cs | Pass that dependency into the existing Merge owner |
| Presentation.Avalonia/ViewModels/MergePresentationViewModel.cs | Store the preparation port |
| Presentation.Avalonia/ViewModels/MergePresentationViewModel.Execution.cs | Prepare before opening Build Settings; forward exact consent only from the confirmed Build |
| Presentation.Avalonia/ViewModels/OutputDeliveryConfirmationViewModel.cs | List identities, reset consent per Open, gate loose and bundle confirmation |
| Presentation.Avalonia/Views/OutputDeliveryConfirmationModal.axaml | Add consent content to the existing scrollable modal |
| Presentation.Avalonia/ViewModels/ShellTextResources.OutputConfirmation.cs | Expose localized consent copy |
| Presentation.Avalonia/ViewModels/ShellTextResources.InputIssues.cs | Render typed script refusal help through the existing issue projection |
| Presentation.Avalonia/Resources/ShellText.resx | English consent/refusal copy and current settings explanation |
| Presentation.Avalonia/Resources/ShellText.zh-Hant.resx | Traditional Chinese equivalents |
| tests/NvtFwCombiner.UiSmoke.Tests/CustomizedMergeScriptRunTests.cs | Seven behavioral test methods, eight cases, with real PowerShell execution and synthetic bytes |
| tests/NvtFwCombiner.UiSmoke.Tests/PresentationTestHost.cs | Supply the same production preparation port in the existing host |
| docs/adr/0086-user-scripts-in-saved-rules.md | Record this narrow owner-authorized activation without accepting the entire Proposed ADR |
| docs/contracts/ui-ports-v1.md | Synchronize wiring, per-Build consent and equal-length UI contract |
| docs/user-scripts/README.md | Synchronize enabled route and explain how to adapt the existing named-artifact example |
| docs/handoff/bugs/BUG-20261216-customized-script-doc-route.md | Record the fixed stale introduction |
| docs/handoff/bugs/BUG-20261216-customized-script-input-name.md | Record the fixed normal named-input failure |

Source size: **151 non-empty lines added, 27 deleted, net +124**, including C#, XAML
and resx under `src/`, measured from the unstaged Git diff. No new source file or abstraction.
Tests and documentation are excluded from this source measurement.

## Verification

All builds/tests acquired and released the heavy-work slot (`PC-NFC-UI`, `scriptsrun`,
60 minutes, narrow scope of the three test projects). The shell explicitly loaded
user-level `NFC_TEST_AREA_ROOT` and set `TEMP`, `TMP`, `TMPDIR` to its existing `temp`
child. NuGet used the existing cache with locked, local-source-only restore. Core
packages were verified offline; no download, SDK installation or check suppression.

Commands/results on the final local source:

- `dotnet build tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj --no-restore --nologo -v minimal`: 0 warnings, 0 errors; includes affected Application, Bootstrap, Presentation and Desktop projects.
- `dotnet build tests/NvtFwCombiner.Application.Tests/NvtFwCombiner.Application.Tests.csproj --no-restore --nologo -v minimal`: 0 warnings, 0 errors.
- `dotnet build tests/NvtFwCombiner.Architecture.Tests/NvtFwCombiner.Architecture.Tests.csproj --no-restore --nologo -v minimal`: 0 warnings, 0 errors; its source remained unchanged in the final rerun.
- UI `dotnet test ... --no-build --no-restore --filter 'FullyQualifiedName~CustomizedMergeScriptRunTests|FullyQualifiedName~OutputConfirmationTests|FullyQualifiedName~OutputConfirmationWarningTests|FullyQualifiedName~OutputConfirmationLabelTests|FullyQualifiedName~ShellViewModelTests.OutputDelivery|FullyQualifiedName~SelectingSameLengthSourceKeepsBuildAvailable'`: **81 passed, 0 failed/skipped**.
- Application `dotnet test ... --no-build --no-restore --filter 'FullyQualifiedName~UserScriptSequenceTests|FullyQualifiedName~UserScriptRunPreparationTests'`: **52 passed, 0 failed/skipped**.
- Architecture `dotnet test ... --no-build --no-restore --filter 'FullyQualifiedName~UserScriptBoundaryTests|FullyQualifiedName~ConceptOwnerRatchetTests'`: **76 passed, 0 failed/skipped**. Existing boundary checks were not relaxed.
- `python -B -m unittest discover -s tests/scripts -p test_customized_merge_script_example.py -v`: **3 passed**.
- `git diff --check`: passed.

New cases in `CustomizedMergeScriptRunTests`:

| Method | Cases | Behavior |
| --- | ---: | --- |
| `ConsentRunsScriptAfterMappings` | 1 | Actual checkbox binding, named original input, complete script output and unchanged original bytes |
| `BeforeConsentDoesNotRunScript` | 2 | Loose and bundle attempts start no script and publish nothing |
| `DecliningDoesNotRunScript` | 1 | Cancel starts no script |
| `NoScriptsRetainsOriginalOutput` | 1 | No consent section and identical complete output |
| `NewBuildRequiresFreshConsent` | 1 | A second Build cannot reuse the previous grant |
| `ChangedSettingsRefuseRunBeforeScriptStarts` | 1 | Changed revision refuses before the marker script runs |
| `ResizedScriptOutputIsNotPublished` | 1 | Actual resize runs but publishes no output |

Final TRX files: `<test-area>/scriptsrun/scriptsrun-{ui,app,architecture}-green.trx`.
The named-input regression failed on the original BindingId projection, and its
failed evidence is retained as `scriptsrun-input-red.trx`; the final implementation
passes the same complete-output test without changing expected bytes.

Final source fingerprint (sorted changed src/tests/canonical docs paths, then NUL,
raw file bytes, NUL; includes the new UI test, excludes this review and bug records):
`1a5a59fc7dbb121b1b7f36cde96d855d928925cf5c05ca608519c1c4c6927701`.

## Review and limits

Two review dispatches only. The initial specialized reviewer reported reading the
forbidden repository skill despite the dispatch restriction and was interrupted.
The primary disclosed that violation; its skill content was not used. The final
fresh default-role agent read only allowed sources, found no code correctness issue,
and identified the P3 stale README introduction, now fixed. It reviewed consent,
revision checks, cancellation, bundle gates, no-script/other workflow paths and length
refusal. After that review, the primary found and corrected named-input forwarding;
that final small correction has primary review and red/green evidence, not another
independent review. Successful consented bundle publication has static review but no
new dedicated end-to-end case; the no-consent bundle case and existing bundle tests ran.

Scoped Polytail disposition: **FAIL / local completion blocked**, not integration-ready.
`python scripts/verify.py --structure-only` was deliberately **not executed** because
its unmodified workflow must read owner-forbidden directories:
`scripts/verify.py:1465` calls `sync_derived.py`; that script reads the skill manifest,
agent files and skill mirrors. `validate_repository.py:616`, `:706` and `:1878` also
read forbidden skill/configuration files. No check was removed, modified or bypassed.
The exact command remains outstanding under the current access restriction.
Protected CI, final-source independent review and integration authority remain outside
this local patch. No release or Golden execution is claimed. Profiles, locks, pins,
Golden files, expected bytes and frozen historical JSON are unchanged.

## UI entry and next slice

Before/after capture: Settings -> Scripts -> import a trusted script, then Merge ->
Customized Merge -> choose IC, source mapping and output length -> Build. Build
Settings now shows script names/hashes and the unchecked consent section; confirmation
becomes available only after consent. Cancel or an empty script list gives the original
non-executing behavior. Use a fresh window and the first mapping for the documented
`customized-merge-map-1` example adaptation. No screenshots were generated in this run.

Next PR: add Skip scripts through the existing preferences owner and page; verify skip
and persistence separately. This patch does not implement or claim Skip.
N-44 is now decided and implemented by the local follow-up below.

## N-44 follow-up (2026-12-16)

State: locally complete and focused checks passed over Slice 1 head
`89135745e5aa027dc6bffbb8eea30b25d88e8379`; no Git writes or GitHub changes.
Risk: R2, existing Application publication policy and Presentation confirmation.
Implementation owner: primary agent, inherited runtime/model configuration.
Owned surfaces: Application execution requests/run service, existing output delivery
modal/view model/resources, the two existing script test files and the four current
documents. One tooling observation is recorded in the existing bug ledger.
Acceptance: longer output confirmed publishes complete bytes; declined/missing
confirmation publishes nothing; equal lengths never ask. Confirmation is transient.
Integration base: `1.3.0`; this patch remains uncommitted for integrator review.

Searched: `git grep -n -E 'ConfirmAsync|ConfirmationAsync|ConfirmationRequest|Request.*Confirmation'`
in Application/Composition and Presentation/ViewModels; `RequestBuildOutputDeliveryAsync`,
`CompositionRunService`, `OutputDelivery`, `Dialog`, `UserScript`,
`AllowedScriptHashes`, `userScriptRequest`, and the concept-owner index.

| Existing owner | Disposition |
| --- | --- |
| `CompositionRunService` commit gate | extend-owner: compare mapping/final lengths after validation, await run-local confirmation before either loose or bundle commit; no callback means refusal through existing issue reporting |
| `AcceptedCompositionExecutionRequest` / `CompositionRunRequest` | extend-owner: carry the transient length-confirmation callback through accepted execution |
| `OutputDeliveryConfirmationViewModel` / `OutputDeliveryConfirmationModal` | extend-owner: reuse the same modal, focus entry, warning style, buttons, Escape/close and language resources while the original Build waits |
| `UserScriptSequence`, range audit, final validation, output writer | reuse: execute scripts once and publish the already validated result through the existing atomic writer |
| CLI execution requests and saved-rule commands | reuse: saved rules expose inspection only; the CLI follow-up below adds explicit per-invocation global-script consent |

Duplication: copies added 0, copies removed 0: confirmation modal, executor,
script runner, issue reporter and publisher. The old fixed-length rejection branch
is replaced by the existing publisher's confirmation gate, not a second policy path.

The gate does not change mappings, script order, writable ranges, integrity rules,
support facts or naming. It authorizes the final length only after the owner's
specified user decision. Profiles, lock/pin files, Golden evidence and expected
bytes are unchanged. The integrator owns structure verification and final independent
head/CI admission; no release or Golden pass is claimed here.

### Files and measured size for this slice only

Paths in the first two rows are relative to `src/NvtFwCombiner.Application/Composition/`
and `src/NvtFwCombiner.Presentation.Avalonia/`, respectively.

| Scope | Files changed |
| --- | --- |
| Application | `AcceptedCompositionExecutionRequest.cs`, `AcceptedSessionCompositionExecution.cs`, `CompositionExecutionExperience.cs`, `CompositionRunRequest.cs`, `CompositionRunService.UserScripts.cs`, `CompositionRunService.cs` |
| Presentation | `ViewModels/MergePresentationViewModel.Execution.cs`, `ViewModels/OutputDeliveryConfirmationViewModel.cs`, new `ViewModels/OutputDeliveryConfirmationViewModel.ScriptResize.cs`, `ViewModels/ShellTextResources.OutputConfirmation.cs`, `Views/OutputDeliveryConfirmationModal.axaml`, `Views/OutputDeliveryConfirmationModal.axaml.cs`, `Resources/ShellText.resx`, `Resources/ShellText.zh-Hant.resx` |
| Tests | `tests/NvtFwCombiner.UiSmoke.Tests/CustomizedMergeScriptRunTests.cs`, `tests/NvtFwCombiner.Application.Tests/UserScripts/UserScriptSequenceTests.CompositionRun.cs` |
| Documents | This handoff, `docs/adr/0086-user-scripts-in-saved-rules.md`, `docs/contracts/ui-ports-v1.md`, `docs/user-scripts/README.md` |

Measured against the Slice 1 head: **101 non-empty src lines added, 15 deleted,
net +86**, including C#, XAML and resx and the untracked new partial file.
The C#/XAML-only subset is 97 added, 13 deleted, net +84. No size or structure
baseline was changed. No new abstraction, executor, publisher or dialog was added.

### Verification and independent review

All builds and tests acquired/released a narrow heavy-work slot with owner
`PC-NFC-UI`, What `scriptsresize`, a 60-minute limit and the two test-project scopes.
The shell loaded user-level `NFC_TEST_AREA_ROOT` and set `TEMP`, `TMP`, `TMPDIR`
to its existing `temp` child. All commands ran in the current console.
No restore or download was requested. The final commands were:

- `dotnet build tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj --no-restore --nologo -v minimal`: **0 warnings, 0 errors**, including affected Application, Presentation, Bootstrap and Desktop builds.
- `dotnet build tests/NvtFwCombiner.Application.Tests/NvtFwCombiner.Application.Tests.csproj --no-restore --nologo -v minimal`: **0 warnings, 0 errors**.
- UI `dotnet test ... --no-build --no-restore --nologo --filter 'FullyQualifiedName~CustomizedMergeScriptRunTests|FullyQualifiedName~OutputConfirmationTests|FullyQualifiedName~OutputConfirmationWarningTests|FullyQualifiedName~OutputConfirmationLabelTests|FullyQualifiedName~ShellViewModelTests.OutputDelivery|FullyQualifiedName~SelectingSameLengthSourceKeepsBuildAvailable'`: **84 passed, 0 failed/skipped**.
- Application `dotnet test ... --no-build --no-restore --nologo --filter 'FullyQualifiedName~UserScriptSequenceTests|FullyQualifiedName~UserScriptRunPreparationTests'`: **54 passed, 0 failed/skipped**.
- `git diff --check`: passed. No structure verifier was run; the integrator owns it.

| Behavior test | Cases | Result |
| --- | ---: | --- |
| `SameLengthScriptPublishesWithoutLengthConfirmation` | 1 | Pass: complete bytes, no length prompt |
| `LongerScriptOutputRequiresConfirmationBeforePublication` | 4 | Pass: confirm/decline for loose/bundle; neither publishes while pending; confirmed complete output is 9 bytes instead of mapping's 8; declined creates neither output file nor bundle |
| `CompositionRunPublishesOrderedSequenceOnlyAfterLengthConfirmation` | 3 | Pass: confirmed, declined and missing callback; one mapping execution and no script rerun; complete original expected bytes retained |

Final logs and TRX: `<test-area>/scriptsresize/behavior-*`.
The initial analyzer failures are retained in `first-*` and `second-*` logs.
The isolated CLI-home first-use certificate side effect and subsequent suppression
are recorded in the bug ledger entry above; no certificate was inspected or removed.

Review: default-role `resize_review`, fresh context without the implementer's
conversation, inherited runtime/model (no separate model or reasoning-effort setting
exposed). Exactly two rounds. The first round hypothesized a disabled confirmation
button; the strengthened test reproduces the retained control's disabled assignment,
observes it enabled when the warning opens and raises its real click event. The final
review independently read those tests and both TRX files and found no material issue.
It confirmed reuse and no mapping/range/order/integrity/support/naming owner drift.
The source/tests SHA-256 fingerprint (sorted changed paths, NUL, raw bytes, NUL;
includes the new partial, excludes documents and generated output) is
`124326f8eb63ac31ad86dcfc7626f02d5250d1b4f254574e31f655c5141e4ff7`.
Shorter/empty results and token cancellation while the warning is open have static
review only; no new dedicated end-to-end cases or release/Golden claim is made.

### UI screenshot entry

Settings -> Scripts: import a trusted script that changes `work.bin` length and
include it in the global list. Merge -> Customized Merge: choose IC, source mapping
and output length -> Build -> consent to the current scripts in Build Settings ->
continue and select the output destination (or confirm bundle delivery). After the
scripts finish, the same Build Settings modal shows only the length warning with
mapping/final byte counts and the existing confirmation/cancel buttons. Capture it
before either decision. No screenshot or private sample file is included in this patch.

## CLI global-script parity follow-up (2026-12-16)

State: locally complete and focused checks passed over `286a0fb03e6099668bfdc01327087bdcff9cc2e0`;
no Git write, integration or publication authorized. Risk: R2, activation of the
existing Customized Merge script contract through CLI. Implementation owner:
primary agent, inherited runtime/model. Owned surfaces: CLI handler/execution
request/report/help, directly affected Bootstrap tests, ADR 0086, UI ports contract,
user-script README, root README and this handoff.

Acceptance: an empty global list keeps existing bytes/messages; configured globals
require invocation-local `--allow-global-scripts`; a changed final length additionally
requires `--allow-script-length-change`. Missing consent starts no script and publishes
nothing. Missing length consent publishes nothing. Both flags admit publication.

Searched: `rg -n 'CliCompositionServices|UserScriptRunPreparation|userScriptSettingsRevision|ConfirmScriptOutputLength'`
in CLI, Bootstrap, Application/Composition and the existing Merge view model;
`CliOptionParser`, `PrintIssuesAsync`, `PrintResultAsync` and the concept-owner index.
Reuse `IUserScriptRunPreparation` and the Bootstrap catalog; extend the existing CLI
handler, issue reporting and accepted execution request wiring. Reuse
`CompositionExecutionExperience`, `CompositionRunService`, `UserScriptSequence`,
`UserScriptRunner` and atomic publication unchanged. No second executor or runner.
Duplication: copies added 0, copies removed 0: script preparation, sequence,
runner, publisher, option parser and issue reporter.

Narrow gate: affected Bootstrap/CLI build with zero warnings and the three new
behavior test methods plus existing Customized Merge option/delivery/refusal tests.
Heavy-work owner `PC-NFC-UI`, What `scriptscli`. Structure verification, independent
review on a committed head and CI remain with the integrator; no Golden or release
claim. No baseline, profile, lock, pin, Golden or expected-byte change is authorized.

### Changed files and size

This follow-up changes five source files under `src/NvtFwCombiner.Cli/`:
`CliApplication.cs`, `CliApplication.Usage.cs`, `CliCompositionRunSupport.cs`,
`MergeCliCommandHandler.cs` and `MergeCliCommandHandler.Result.cs`.
The handler receives the existing preparation port directly from Bootstrap,
without expanding the shared service graph or adding another executor.
The request helper forwards exact consent/revision and the transient length
decision; the existing result printer retains the length warning even with
`--report`. Build alone accepts the two flags; Preview remains unchanged.

Tests: new `GeneralMergeCliCommandTests.Scripts.cs` plus required port wiring in
`CliTestHarness.cs`, `CliExecutionRefusalTests.cs` and
`FirmwareInspectionSnapshotTests.GeneralMergeConflicts.cs`, all under the existing
Bootstrap test project. Documents: ADR 0086, UI ports contract, user-script README,
root README and this handoff.

Non-empty `src` lines: **56 added, 7 deleted, net +49** against this follow-up's
base head. The five affected source files total **718 before, 767 after**.
No source file, abstraction or baseline was added.

### Verification

All builds/tests and the format check acquired and released the heavy-work slot
with owner `PC-NFC-UI`, What `scriptscli`, narrow Bootstrap test-project scope.
Every shell loaded user-level `NFC_TEST_AREA_ROOT` and explicitly set `TEMP`, `TMP`
and `TMPDIR` to its existing `temp` child. Both first-use suppression variables
were set before the first .NET call. Restore used the existing package cache,
locked mode and the existing local package source; lock and pin files are unchanged.

Commands on the final source:

- `dotnet build tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --no-restore --nologo -v minimal`: **0 warnings, 0 errors**.
- `dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --no-build --no-restore --nologo --filter '(FullyQualifiedName~GeneralMergeCliCommandTests&FullyQualifiedName!~GeneralMergeV2RejectionDoesNotDisableUnrelatedWorkflows)|FullyQualifiedName~CliExecutionRefusalTests|FullyQualifiedName~FirmwareInspectionSnapshotTests|FullyQualifiedName~CliOptionParserTests'`: **186 passed, 0 failed, 0 skipped**. This is a focused run, not a full-suite or Golden run.
- `dotnet format whitespace tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --no-restore --verify-no-changes --include <nine changed C# files>`: **passed**.
- `git diff --check`: **passed**. Structure verification was not run; it belongs to the integrator.

| New behavior method | Cases | Result |
| --- | ---: | --- |
| `GlobalScriptsWithoutConsentStopBeforeExecution` | 1 | Pass: both configured identities listed, no script marker or output |
| `ConsentedGlobalScriptsPublishCompleteOutput` | 2 | Pass: same-length and confirmed resized complete bytes, original input unchanged, next invocation requires consent, settings unchanged |
| `GlobalScriptLengthChangeWithoutFlagPublishesNothing` | 1 | Pass: script ran, no output, both lengths and flag visible even with JSON report |

The same four cases failed before the product correction: the missing-consent run
returned 0 instead of 1, and the three flag-bearing attempts returned unknown-option
exit 64. Red/green TRX files remain under `<test-area>/scriptscli/`; final logs are
`scriptscli-build.log`, `scriptscli-green.log` and `scriptscli-format.log` under the
test root. These results cover the uncommitted patch, not a newly committed head.
Source/tests fingerprint (sorted changed source/test paths, UTF-8 path, NUL, raw
bytes, NUL): `ca80555d52c99c37b1888eaf6a1efe02c82401a41981c39144cc83fc6c732f90`.

Independent review: fresh default-role `cli_script_review`, no author conversation,
inherited model/reasoning configuration, read-only scope. Two rounds total: static
review followed by evidence verification. Final verdict: **no findings**. The reviewer
read build/red/green artifacts, verified all four new cases and independently
recomputed the source/tests fingerprint above. The format log was empty; its exit 0
comes from the primary's execution record. No code/test changes followed review.

Scoped contract/owner audit: every requested behavior maps to the CLI preparation
and flag projection, unchanged Application admission/sequence/publication gates,
the new behavior cases and existing no-script/refusal/delivery tests. No mapping
bytes, write ranges, order, integrity or support declarations changed. There is no
second preparation policy, sequence, runner or publisher. Final committed-head
admission, structure verification and protected CI remain integrator responsibilities;
this local result is not an integration or release certification.

### CLI commands

After reviewing the names and hashes from a refused attempt, consent to globals:

```text
nvt_fw_combiner customized-merge build --profile NT51926 --size 8 --mapping 0+4+4=source.bin --output output.bin --allow-global-scripts
```

If those scripts change length, explicitly permit that change for the invocation:

```text
nvt_fw_combiner customized-merge build --profile NT51926 --size 8 --mapping 0+4+4=source.bin --output output.bin --allow-global-scripts --allow-script-length-change
```

## N-45 backend: run-local Skip (2026-12-18)

State: Application and CLI backend only. No screen, no persistence, no schema, profile,
Golden or testdata change. Risk R2. The screen belongs to PC-NFC-UI.

What the screen can use:

- `UserScriptRunPreparationRequest(expectedRevision, allowedScriptHashes, skippedScripts)`
  and `AcceptedCompositionExecutionRequest(..., skippedScripts)` take exact name/hash
  identities for one run.
- `PrepareRunAsync(new(skippedScripts: ...))` leaves skipped globals out of
  `ConfirmationRequired` and out of the interpreter check, and keeps them in
  `Preparation.Globals` so the audit lists them as `SkippedByRule`.
- If every configured global is skipped, preparation returns `Ready` with a non-empty
  `Globals`. `MergePresentationViewModel.RequestBuildOutputDeliveryAsync` today treats
  only `ConfirmationRequired` as script intent. A run with no script request runs no
  script and gives the same bytes. Pass the revision and the skips to the run only if
  the screen needs the audit and the stale-settings check.
- Skips are checked against configured globals in the CLI only. A screen that builds the
  skip list from the configured globals cannot name a missing one.
- Pass the same skips to the first preparation, to the confirmation list and to the
  run request. The run prepares again with them, so a mismatch refuses the run.
- A skip never matches another hash or name. A global whose hash changed is not skipped.

Decision still open (not made here): where the user's skip choice is stored. This change
stores nothing. The documented port says run-local skips do not change the settings
revision, so a stored choice that changes the revision needs its own decision.

## N-45 screen (2026-12-19)

Customized Merge starts each Build with all globals checked in Detail. Changing a row
clears consent. Skipping every row hides the consent box and allows Build without it.
Confirmation sends the original revision, checked hashes and unchecked name/hash pairs
for this Build only. A Fill byte change keeps the selection and consent. Nothing is saved.
