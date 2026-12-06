# UI data ports v1

Status: Application contracts for the 1.3.0 UI. C4 catalog and interpreter settings
have production storage and Bootstrap registration. Bootstrap also connects script
execution to accepted Customized Merge sessions. Desktop does not hand the catalog or
the settings to the UI yet. Other staged surfaces retain their section-specific
implementation boundaries.
Admission: R2; base trunk `1.3.0`, lanes `nfc-ui-ports`, `nfc-scrport` and `nfc-inxports`; primary agent owns the added Application contracts,
UiPorts fixtures, scoped architecture guard and this document. The host owns
compilation, contract/architecture tests and independent contract review.
No firmware bytes, profiles, support, checks, range rules or output behavior change.

## Shared messages and invariants

`UiPortMessage` contains a localization code plus immutable `RuleValue` arguments;
`IcFileLocation` projects a logical file reference and nullable one-based marks.
No message text is parsed. Null marks mean unavailable. Collections are non-default
immutable collections; snapshots are replaced whole. Adapters perform IO, preserve
last-good state on failure, and translate existing owner results without revalidating
their semantics. Undefined enums and unsupported edits are typed refusals.
Expected cancellation of a method declared here is a refusal, not a successful write.
Members inherited from `IUserScriptLibrary` keep their
existing behavior: an adapter throws `OperationCanceledException` there. A cancelled editor call is
`Unavailable` with `ic.edit.cancelled`, a cancelled catalog call is Refused with `Unavailable`.

## C1: IC file state

Port: `IIcFileStateSession.Current`, `Changed`, `ReloadAsync`.
New projections: `IcFileOrigin`, `IcFileValueChange`, `IcFileState`,
`IcFileLoadProblem`, `IcFileStateSnapshot`. They expose file/source provenance,
old/new typed scalars and source marks without a Profiles dependency.
The future `IcFileSessionAdapter` projects `IcTreeSnapshot`, `IcSnapshotUnit`,
`SourceOrigins`, `ValueOrigins`, `IcOverrideReportEntry` and `IcChangeIssue`.
Disposition: **reuse** those facts; **extend-owner** with an Application publication
seam; **reject-duplicate** watchers, hashers, loaders and support inference.
Source codes use `ic.change.<IcChangeIssueCode>`; source-validation arguments retain
the original cause code/subject. IO and cancellation have separate `ic.reload.*` keys.
A refused reload publishes located `Refusal` problems beside the same last-good files.
`ic.change.BaseChanged` is a `Notice`: the new files are adopted and the stale override is
not applied. `IcFileState.Origin` covers every source of the unit, shared files included. Successful
partial reload preserves unaffected file objects. Adopt before notifying once;
isolate observer exceptions. Identical user shadows remain user-modified.

## C2: IC editing

Port: `IIcFileEditor` (Open, Validate, Save, RestoreField, RestoreFile).
New projections: `IcFileTargetKind`, `IcFileEditTarget` mirror `IcOverrideTarget`;
`IcFileFieldKind`, `IcFileField` supply label keys, scalar kind, allowed values,
children, explicit target and read-only reason. `IcFileEditDocument` retains the
formatter-produced H3 stamp; `IcFileEdit` carries value and mandatory reason;
`UiPortFieldIssue` locates a message by field id. Scalars reuse `RuleValue`.
`IcFileEditResult` variants: Opened, Valid, Saved, Invalid, BaseChanged,
CannotWrite, NotFound, Unavailable. Invalid/stale/unwritable transactions save nothing.
Validate neither writes nor publishes. BaseChanged never authorizes a new H6 stamp.
RestoreField preserves other customizations; RestoreFile reveals packed content.
The future `IcFileEditorAdapter` reuses `IcOverrideReader`, `IcOverrideValidator`,
`IcOverrideApplier`, schema/binders and `IcTreeReloader`; disposition **extend-owner**
through projections, **reject-duplicate** validation or base hashing.
Only existing scalar targets allowed by the override schema are editable. Unsupported
source-shadow field restoration must refuse; whole-file shadow removal already exists.

## C3: one rule row and one file lifecycle

Port: existing `ISavedRuleFileService`, extended in its Steps partial with ReadSteps
and EditSteps. Both interface members are abstract. The lifecycle returns Unavailable
when its format does not implement `ISavedRuleStepCodec`. The existing lifecycle,
storage and codec remain the sole file owners.
New projections: `RuleRunStepKind`, `RuleRunStepComparison`, `RuleRunStepCondition`,
`RuleRunStep`; `SavedRuleStepProjection` and `SavedRuleStepEditResult` are receipts.
General Merge and General Replace use this same row type. `RuleRunHandle` retains
the original canonical declaration and kind-specific data; a row is neither a second
Saved Rule declaration nor an executable operation. Input/output ranges reuse checked
`FirmwareAddressedRange` / `ByteRange`: named spaces, half-open bounds. Length and
output address are derived. Conditions are conjunctive; canonical intervals project
as AtLeast plus Below. The canonical evaluator alone decides conditions.
The Steps extension of `SavedRuleDocumentLifecycleUseCase` uses
`SavedRuleStepCodec` to project `SavedRuleStep` / `IcStep`, edits through
`SavedRuleReader` / `SavedRuleWriter`, then uses the existing Edit/Save lifecycle.
Disposition: **reuse** lifecycle, revision, diagnostics and RuleRun; **extend-owner**
for row projection; **reject-duplicate** step grammar, writer or Merge/Replace model.
Legacy files return RebuildRequired; unknown fields return InvalidDocument with
UnknownField diagnostics; changed raw bytes return ChangedOnDisk with observed revision.
All other existing `SavedRuleFileStatus` refusals remain intact; no exception text parsing.
Current v1 cannot persist enabled/notes, conditions or all canonical step kinds;
unsupported edits return InvalidDocument plus `saved-rule.step.unsupported-edit`.
A script row with an explicit phase cannot move to another list that disagrees with
that phase. Reordering such a row inside `steps` does not change its run phase. A
document with comments refuses step reads and step edits. A new row needs a retained
built-in row as its template, and a row keeps its region. Other refusals include
`saved-rule.step.stale-handle`, `saved-rule.step.region-reference-required`,
`saved-rule.step.invalid-list`, `saved-rule.step.invalid-row`,
`saved-rule.steps.invalid-session`, an invalid range or scalar, and a duplicate id.
Opaque handles must be scoped to their opened declaration. Preserve all non-edited data.

## C4: script library and run data

Port: `IUserScriptCatalog` extends the existing library port.
New projections: `UserScriptCatalogEntry`, `UserScriptCatalogSnapshot`,
`UserScriptCatalogResult` (Ready, or Refused with a `UserScriptStoreFailure` and, for a removal,
`UsedByRules`), `UserScriptGlobalsEdit`, `UserScriptGlobalEntry`, `UserScriptInterpreter`,
`UserScriptInterpreterId`. `UserScriptStoreFailure` gains StaleRevision, DuplicateScript,
InvalidTimeout, InterpreterNotFound, InterpreterLanguageMismatch, InUse, InvalidGlobals and
InvalidInterpreterPath.
`SaveGlobalsAsync` replaces the complete ordered list against `Revision`. `RemoveAsync` removes
one exact imported version. Timeouts are whole seconds within the host bounds. Interpreters come
from the application list and expose no path. `UserScriptInterpreter.Version` is nullable:
null means that the interpreter has not been probed. The revision changes on library
and global mutations; interpreter settings saves must share this same revision.
Run-local skips do not change it.
`UserScriptCatalog` composes `UserScriptLibrary`,
`UserScriptUserFolder` and `UserScriptInterpreterResolver` without another importer,
lock, revision mechanism or atomic writer.
Disposition: **reuse** identity, language, import, sequence steps and audit;
**extend-owner** for enumeration, usage, global settings and removal; **reject-duplicate** importer or consent policy.
Entries retain name/hash/language and explicit `UsedByRules`. The read-only
`Approved` compatibility projection is always false; no catalog can grant consent.
`UserScriptCatalogSnapshot` ends with optional `bool RuleUsageComplete = false`.
The formal adapter sets it false: an empty `UsedByRules` list does not prove that a
version is unused. Production policy is an empty known-rule reader because NFC has
no managed rule folder and Desktop does not open saved rules. There is no disk scan,
recent-rule inventory or new rule-source port. `RemoveAsync` still refuses globals
and every known rule reference. The dormant adapter leaves `LastRun` null.
Globals retain order. Skips are exact name/hash identities, scoped to the query/run;
stale skips remain declared but cannot skip a changed hash or rewrite the previous run.
Owner decision 2026-12-05: every run requires its exact hashes in
`RuleRunRequest.AllowedScriptHashes`. Import and settings writes never approve.
The persisted approval ports and operations are removed. Legacy approval files
are left untouched and cannot admit any run. RuleRun/sequence returns every
missing name/hash together before execution.
`RuleRunScriptAudit` retains all existing warning enums, regions/ranges, lengths,
script-authored messages and skip/applicability dispositions. Translate host warnings
from enum plus audit facts; render script-authored text as data, never parse host prose.

### Customized Merge run preparation

`IUserScriptRunPreparation.PrepareRunAsync(UserScriptRunPreparationRequest, CancellationToken)`
is implemented by the existing `UserScriptCatalog`. It starts no user script. It reuses
catalog discovery, which may start version-only probes for configured interpreters before
consent; default discovery does not probe. Cancellation and catalog failures retain their
typed `UserScriptStoreFailure` values. Preparation does not lock settings for a future run.

The request owns normalized `AllowedScriptHashes` for this attempt and nullable
`ExpectedRevision` (null for initial preparation). A mismatch returns
`UserScriptRunPreparationResult.Refused(StaleRevision)`. `Ready(Preparation)` and
`ConfirmationRequired(Preparation, Confirmation)` carry the same immutable
`UserScriptRunPreparation(Revision, Globals, Interpreters)`: ordered existing
`UserScriptSequenceStep` values with empty parameters, existing timeout defaults and
path-free interpreter descriptors. Interpreter selection remains the catalog's one known
interpreter per language; an absent automatic interpreter returns `InterpreterNotFound`.
`Confirmation` reuses `RuleRunResult.ConfirmationRequired`, containing every missing
`RuleRunConfirmation("rule.script.approval-required", Subject) { Sha256 }` at once.
Consent is hash-based, so aliases of allowed bytes need no additional grant.

The screen retries with the confirmed hashes and preparation revision. The accepted
execution request carries immutable `AllowedScriptHashes` and nullable
`UserScriptSettingsRevision`. The run-service seam accepts a
`CompositionRunRequest.UserScriptRequest` containing the existing
`UserScriptRunPreparationRequest`. Nonempty globals require the confirmed revision.
The run service prepares through `IUserScriptRunPreparation`, then rechecks that revision
after sequence source admission and immediately before the sole mapping callback.
Only Customized Merge accepts this intent; other modes refuse it without execution.
No intent retains the existing execution path, including CtrlRAM Replace.

`CompositionRunReport.UserScripts` is an optional `CompositionUserScriptRunSummary`.
Its typed `Preparation` retains the complete preparation result; `Confirmation` and
`SettingsRevision` give the screen every missing hash and the revision for retry.
`Sequence`, `Code`, `StoreFailure` and `Audit` retain terminal and host evidence.
The serialized summary omits the in-memory `Preparation`/`Sequence` objects and their
output copies; it includes the confirmation, revision, terminal code, store failure and
ordered audit. Final validation, output size/hash, delivery and publication all consume
the sequence's final bytes. Script refusal or cancellation publishes no output.
Mapping operation evidence remains intact when a later script fails. Writable work
ranges come only from compiled operation declarations, clipped to the current length;
there is no physical region or field inference. Existing resize behavior is retained.

A new Build collects consent again. The screen stores no consent, passes no executable
path and classifies no error text. Bootstrap registers preparation and forwards accepted
Customized Merge sessions to this seam. Desktop consent and recovery wiring remain
integration work. The scope is Customized Merge in 1.3.0. CLI and skipping globals are
outside this contract.

The separate language-level settings port is `IUserScriptInterpreterSettingsRepository`;
`IUserScriptCatalog` does not inherit it. Its exact signatures and result records are:

```csharp
ValueTask<UserScriptInterpreterSettingsResult> ReadInterpreterSettingsAsync(CancellationToken cancellationToken);
ValueTask<UserScriptInterpreterSettingsResult> SaveInterpreterSettingsAsync(
    UserScriptInterpreterSettingsEdit edit, CancellationToken cancellationToken);
UserScriptInterpreterSettingsEdit(UserScriptInterpreterSettings Settings, long Revision);
UserScriptInterpreterSettingsResult.Ready(UserScriptInterpreterSettings Settings, long Revision);
UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure Failure);
```

The port reuses `UserScriptInterpreterSettings(PythonPath, PowerShellPath)`. Null selects
platform discovery; every non-null path must be fully qualified or return
`InvalidInterpreterPath`. A stale edit returns `StaleRevision`. Settings reads and saves
must start no process. A null interpreter on a global row continues to mean automatic;
saving language settings must not rewrite those rows.

The caller supplies `<localStateDirectory>/user-scripts/`; no storage adapter discovers
a machine folder. Existing scripts, globals, revision and lock names remain
unchanged; legacy approval files are preserved without reading their content.
`script-interpreters.json` is a strict, source-generated, one-MiB JSON document
with required `schemaVersion` (integer 1), `pythonPath` and `powerShellPath` fields.
Unknown, duplicate, missing and wrongly typed fields are refused; malformed JSON is
`Unavailable`, excessive bytes are `TooLarge`, and invalid paths are
`InvalidInterpreterPath`. Corrupt bytes are preserved. Missing settings select null
paths. An existing interpreter document makes a missing revision `Unavailable`, just
like an existing approvals, globals or script document; it cannot reset the store to 0.

`SaveInterpreterSettingsAsync` validates the replacement before storage access, then
checks existing settings/revision under shared store custody before reserving a revision.
Invalid paths, stale revisions,
corrupt documents and a lost revision cannot change any persisted document or reserve a
number. The existing `AdvanceRevisionAsync` reserves before atomic settings promotion:
an I/O failure or cancellation after reservation can consume a revision number while
leaving the settings document unchanged. Cancellation returns `Refused(Unavailable)`;
callers reload settings and the shared revision before retrying. No second revision path
or rollback is introduced.

Catalog discovery reuses the resolver with these stored settings. With no saved path,
discovery may list an interpreter without launching it and its version stays null.
An unresolved saved path never falls back to platform discovery. Only a resolved saved
path can reach the existing staged host's version-only probe, fixed environment and
separate five-second timeout. A version is two to four dot-separated numbers. It may be
followed by `-` and up to 32 letters, digits, dots or hyphens, or by `a`, `b` or `rc` and
up to four digits. A final `+` is also accepted. Surrounding spaces are removed
first, and for Python also a leading `Python `. Every other text is refused. Probe
failures retain the existing whole-catalog `Unavailable` refusal; missing explicit global
interpreter selections still retain `InterpreterNotFound`. Settings reads and saves start
no probe. Catalog operations probe under the shared store lock, so a settings read or save
can wait for a running probe.

A stopped import can leave the atomic writer's temporary or lease file beside a version.
The catalog ignores those names. Any other unknown entry in a script folder returns
`UnsafePath`. `RemoveAsync` deletes only the exact unused imported version. It never
reads, rewrites or removes legacy approval files, including for same-hash aliases.

`UserScriptCatalog` implements both ports. `CompositionHostServices` exposes the same
instance through `UserScriptCatalog` and `UserScriptInterpreterSettings`.
`PresentationHostServices` accepts both as optional services, but Desktop does not pass
them yet. A global row whose interpreter no longer resolves refuses reading, saving and
removal with `InterpreterNotFound`, so Desktop wiring waits for a screen that can recover
from that refusal. The catalog lives under the explicitly supplied local state directory
and uses the existing staged host and process runner for version probes. Bootstrap also
registers preparation and the sequence for accepted Customized Merge sessions, forwarding
per-run hashes and settings revision to the composition run request. The staged host reads
interpreter settings for each invocation and refuses with `StaleRevision` if they
do not match the confirmed revision. No check follows the read of the last invocation,
so a later settings change does not refuse that run. Preparation admits retained binding names
before returning consent; unsupported or case-conflicting slots return a named
`UnsupportedInput` and a `composition.script.input-binding-unsupported` issue.
For a fresh attempt, an observed empty global list needs no writable lock,
revision ledger or interpreter probe and retains ordinary composition execution
and reporting. An unreadable global-list
document still refuses. A retry with an expected revision retains the read-only
revision check even when globals have since been removed. Construction does not read or
create the store. Persistence and wiring tests use isolated local-state directories.
Desktop consent/recovery wiring and the separate RuleRun route remain integration work.

## C5: generic vendor options

Owner approval: 2026-12-02; [ADR 0092](../adr/0092-generic-vendor-options-port.md)
replaces the footer-only selection design before any production implementation.
Port: `IVendorOptionsSession` (`Vendors`, `SelectedVendor`, `Capabilities`,
`SetToggle`, `SetChoice`, `OutputLength`, `Problem`, `Changed`).
The dialog and synthetic fake consume this contract. Profile data, its data file
and schema, the production adapter and Standard Merge wiring are not built yet;
this contract does not claim changed firmware output.

`VendorChoice(Id, Kind, DisplayName)` publishes literal names in `VendorKind`
order (`PanelMaker`, `Tier1`, `Oem`), preserving data order within each group.
`Vendors` is owned and read-only. It is empty when the IC/mode declares no vendor
capability; temporarily unavailable vendors remain listed. Presentation omits
empty group captions and does not sort or filter the list. `SelectedVendor`
accepts a published value or null (None). None activates no capabilities and
leaves the existing output unchanged. Selection writes immediately. A new
session, IC or mode starts with no vendor selected; selection is never persisted.
Switching vendors retains their settings within the current context.

While a dialog is open, the host keeps the IC and mode fixed, and a setting the
dialog has changed stays writable until the dialog closes, so Cancel can write
the opening values back. Cancel, Escape and close restore opening selections and
settings through the same setters; Continue keeps the accepted writes. There is
no additional restore API or persistence mechanism.

`Capabilities` publishes the selected vendor's complete ordered capabilities,
or empty for None. `VendorCapability(Id, TypeId, TitleKey, IsAvailable, Reason,
Settings)` owns its read-only setting projections. Unavailable capabilities
remain published with their typed reason; Presentation must not infer availability
from IC names, filenames, vendor identities or integrity observations.
`VendorToggleSetting(Id, Value, CanChange, Reason)` and
`VendorChoiceSetting(Id, Value, Choices, CanChange, Reason)` carry current
permissions. `VendorOptionChoice(Value, Label, IsVerified)` carries an exact
ordinal value, literal label and sample-matching status; verification does not
claim Golden certification. Choice lists are complete, owned, read-only and in
declared order.

`SetToggle(capabilityId, settingId, value)` and
`SetChoice(capabilityId, settingId, value)` immediately assign the selected
vendor's published setting. Unknown, unavailable or read-only targets refuse
without changing accepted values. A choice accepts an exact published Value or
null; a foreign value refuses with `Problem`.

The shared `VendorFooterOptionIds` identify TypeId `appended-footer`, TitleKey
`vendor.append-footer`, toggle `enabled` and choice `method`. Footer switches
start off in each new context. The method defaults to the published `checksum32`
value regardless of position. A missing default leaves it null, never row zero.
A footer cannot enable without a published selected method. Clearing the method
disables its toggle; disabling the toggle retains the accepted method.
The dialog shows feature rows only after selecting a vendor, and the method
drop-down only while the footer is on. Declared but unavailable switches are
disabled with the reason in a tooltip. When no vendor capability is declared,
the section is hidden.
An unverified method adds a triangle warning to the bottom status line without
changing the existing Continue/validation policy.

`OutputLength` is the complete nonnegative length from the planner used by Build,
including enabled vendor capabilities. Null means not yet calculable:
Presentation retains its existing size display and never calculates a footer
length. The output size row renders the port's length.

`Problem` reuses `UiPortMessage` with typed `RuleValue` arguments. The message
codes are:

| Code | Meaning |
| --- | --- |
| `vendor-options.unavailable` | The capability is unavailable for the current IC/mode. |
| `vendor-options.read-only` | The setting is read-only. |
| `vendor-options.method-required` | Enabling the footer requires a selected published method. |
| `vendor-options.unknown-choice` | The assigned choice is not published. |
| `vendor-options.unknown-vendor` | The assigned vendor is not published. |
| `vendor-options.unknown-setting` | The capability, setting or setting kind is not a valid target. |

`Changed` is an `EventHandler` notification: adopt all state first, notify once
per effective change (including a changed refusal), and isolate observer
exceptions. Equal assignments and equal context publications are silent.
Dialog subscribers reread coherent port state on the UI thread and unsubscribe
on close. Queued notifications must not change a closed dialog or introduce stale
or duplicate rows after reopening.

Owner search: `VendorFooterCalculator` and `VendorFooterBuilder` retain pure
byte ownership; `IcFileTreeLoader.BindInvocations` and the canonical integrity
method table retain method facts. Vendor and capability declarations will be
profile data. Disposition: **reuse** these owners and `UiPortMessage`;
**extend-owner** Application `UiPorts` for run-local generic options;
**reject-duplicate** calculators, method tables, YAML readers, executors and
UI-owned firmware decisions. A future adapter must use the existing shared
planner/executor and satisfy its firmware admission gates.

The copyable fake is `Application.Tests/UiPorts/FakeVendorOptionsSession.cs`;
synthetic declarations are in `VendorOptionsSamples.cs`. The abstract contract
suite and fake driver live in `Bootstrap.Tests/UiPorts`. The actual dialog
bindings and lifecycle tests live in `UiSmoke.Tests/VendorOptionsDialogTests`.
C1 and C5 fakes reuse `TestEventPublisher`; the architecture guard rejects copied
observer dispatch and direct Presentation access to footer calculators/builders.

## Evidence and remaining work

Each contract has one copyable fake; C1-C4 abstract contract suites live in
`tests/NvtFwCombiner.Application.Tests/UiPorts`, and C5's suite lives in
`tests/NvtFwCombiner.Bootstrap.Tests/UiPorts`; fixture drivers arrange real sources
and failures when an adapter runs the same suite. C1-C4 fakes include empty, normal,
each refusal and 500-row data; C5 uses synthetic vendor/capability publications,
including empty and missing-default cases. They are not production implementations.
The existing Presentation architecture guard is extended with forbidden owner symbols
and negative controls; staging registration guards remain in force.
Undecided/outside this contract: production adapter wiring beyond the C4 registration above,
source-shadow scalar rewrite,
typed new-step creation, persisted enabled/notes and wider Saved Rule step vocabulary.
Those operations must remain unavailable/refused until their owners support them.
