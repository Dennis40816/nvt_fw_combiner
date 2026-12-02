# UI data ports v1

Status: Application contracts for the 1.3.0 UI. C4 catalog and interpreter settings
have production storage and Bootstrap registration. Desktop does not hand them to the UI
yet, and script execution remains dormant. Other staged surfaces retain their
section-specific implementation boundaries.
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
Members inherited from `IUserScriptLibrary` and `IUserScriptApprovalRepository` keep their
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

Port: `IUserScriptCatalog` extends existing library and approval-repository ports.
New projections: `UserScriptCatalogEntry`, `UserScriptCatalogSnapshot`,
`UserScriptCatalogResult` (Ready, or Refused with a `UserScriptStoreFailure` and, for a removal,
`UsedByRules`), `UserScriptGlobalsEdit`, `UserScriptGlobalEntry`, `UserScriptInterpreter`,
`UserScriptInterpreterId`. `UserScriptStoreFailure` gains StaleRevision, DuplicateScript,
InvalidTimeout, InterpreterNotFound, InterpreterLanguageMismatch, InUse, InvalidGlobals and
InvalidInterpreterPath.
`SaveGlobalsAsync` replaces the complete ordered list against `Revision`. `RemoveAsync` removes
one exact imported version. Timeouts are whole seconds within the host bounds. Interpreters come
from the application list and expose no path. `UserScriptInterpreter.Version` is nullable:
null means that the interpreter has not been probed. The revision changes on library,
approval and global mutations; interpreter settings saves must share this same revision.
Run-local skips do not change it.
`UserScriptCatalog` composes `UserScriptLibrary`, `UserScriptApprovalStore`,
`UserScriptUserFolder` and `UserScriptInterpreterResolver` without another importer,
lock, revision mechanism or atomic writer.
Disposition: **reuse** identity, language, import, approvals, sequence steps and audit;
**extend-owner** for enumeration, usage, global settings and removal; **reject-duplicate** importer or consent policy.
Entries retain name/hash/language, exact-hash approval and explicit `UsedByRules`.
`UserScriptCatalogSnapshot` ends with optional `bool RuleUsageComplete = false`.
The formal adapter sets it false: an empty `UsedByRules` list does not prove that a
version is unused. Production policy is an empty known-rule reader because NFC has
no managed rule folder and Desktop does not open saved rules. There is no disk scan,
recent-rule inventory or new rule-source port. `RemoveAsync` still refuses globals
and every known rule reference. The dormant adapter leaves `LastRun` null.
Globals retain order. Skips are exact name/hash identities, scoped to the query/run;
stale skips remain declared but cannot skip a changed hash or rewrite the previous run.
Import does not approve. Use typed ReadApprovalAsync/SetApprovalAsync, not the inherited
legacy void approval method. First-run confirmations come from RuleRun/sequence;
single-run consent uses `RuleRunRequest.AllowedScriptHashes`, independent of storage.
`RuleRunScriptAudit` retains all existing warning enums, regions/ranges, lengths,
script-authored messages and skip/applicability dispositions. Translate host warnings
from enum plus audit facts; render script-authored text as data, never parse host prose.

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
a machine folder. Existing scripts, approvals, globals, revision and lock names remain
unchanged. `script-interpreters.json` is a strict, source-generated, one-MiB JSON document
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
`UnsafePath`. `RemoveAsync` first revokes the approval of the content hash, including other
names with the same content. The revocation stays when the following deletion fails.

`UserScriptCatalog` implements both ports. `CompositionHostServices` exposes the same
instance through `UserScriptCatalog` and `UserScriptInterpreterSettings`.
`PresentationHostServices` accepts both as optional services, but Desktop does not pass
them yet. A global row whose interpreter no longer resolves refuses reading, saving and
removal with `InterpreterNotFound`, so Desktop wiring waits for a screen that can recover
from that refusal. The catalog lives under the explicitly supplied local state directory
and uses the existing staged host and process runner for version probes only, without a
configured script execution adapter. Construction does not read or create the store.
Persistence and wiring tests use isolated local-state directories. Script execution, the
sequence and the rule-run route remain dormant under ADR 0086.

## C5: optional Standard Merge vendor footer selection

Owner decisions: 2026-12-01 13:50 (UI control for the optional footer) and
2026-11-27 14:38 (implemented calculators; one profile method table).
Port: `IVendorFooterSession`; projection: `VendorFooterMethodChoice(byte Code,
string Algorithm)`. This is a selection seam only, with no production adapter,
registration, execution, output-length, layout, reporting or CLI change.

`IsVendorFooterAvailable` projects the current IC/mode's explicit declaration
of the optional step. It never infers availability from an IC name, file name,
method table, integrity observation or UI mode label. Unknown integrity cannot
be treated as none or as permission to enable the step.
`VendorFooterMethods` is an owned read-only publication of the complete ordered
`methods` sequence in `profiles/ic-files/tools/integrity-methods.yaml`.
Codes and exact ordinal algorithm identifiers come from that table; the UI
neither sorts, filters, renumbers nor supplies a second algorithm list.

Each new session starts with `IsVendorFooterEnabled = false`; it is never saved
across application starts. `SelectedVendorFooterMethod` defaults to the table
entry for `checksum32`, independent of its code and position. An empty table or
missing default leaves selection null and enablement false; never select row
zero or synthesize a code. Only an exact published code/algorithm pair or null
can be assigned. A matching value resolves to the published entry. Null clears
selection and disables the option; disabling alone retains selection. A newly
published IC/mode context resets the option to disabled and reselects its
declared table default.

`VendorFooterProblem` reuses `UiPortMessage`: `vendor-footer.unavailable` for an
undeclared/unavailable step, `vendor-footer.method-required` for no selection,
and `vendor-footer.unknown-method` for an out-of-table assignment. An attempted
enable without availability or selection refuses without enabling. An invalid
method assignment preserves the last accepted selection and enablement; it
does not authorize execution. A subsequent accepted assignment clears the last
assignment refusal, while any current unavailability/missing-selection reason
remains visible. This port makes no claim about execution readiness beyond its
selection state.

`Changed` is an `EventHandler` notification: adopt all state first, notify once
per effective change (including a changed refusal), and isolate each observer's
exception. Equal assignments and equal context publications do not notify.
Subscribers reread the port's coherent state on its UI-thread lifecycle.

Owner search: `VendorFooterCalculator` and `VendorFooterBuilder` own pure bytes;
`IcFileTreeLoader.BindInvocations` and the integrity method table own method
facts. Disposition: **reuse** those owners and the existing `UiPortMessage`;
**extend-owner** Application `UiPorts` for the transient selection seam;
**reject-duplicate** calculators, builders, method tables, YAML readers and
UI-owned firmware decisions. Domain helpers remain internal and are not exposed
or called by this port. No dependency direction changes. The future adapter
must project admitted profile declarations and methods, and separately satisfy
the existing execution and firmware admission gates.

The copyable fake is `Application.Tests/UiPorts/FakeVendorFooterSession.cs`.
The abstract contract suite and profile-backed fixture live in
`Bootstrap.Tests/UiPorts`, which already has access to the canonical Profiles
reader/schema and Application contracts. Bootstrap links that same fake;
no new project reference or friend assembly is required. The fixture reads the
original table, never a second code/algorithm list. C1 and C5 fakes share
`TestEventPublisher`; an architecture ratchet forbids restoring the copied
observer-dispatch loop. The existing Presentation owner-bypass guard also
rejects direct calculator/builder access, with positive and negative controls.

## Evidence and remaining work

Each contract has one copyable fake; C1-C4 abstract contract suites live in
`tests/NvtFwCombiner.Application.Tests/UiPorts`, and C5's suite lives in
`tests/NvtFwCombiner.Bootstrap.Tests/UiPorts`; fixture drivers arrange real sources
and failures when an adapter runs the same suite. C1-C4 fakes include empty, normal,
each refusal and 500-row data; C5 uses the profile table plus empty and missing-default
cases. They are not production implementations.
The existing Presentation architecture guard is extended with forbidden owner symbols
and negative controls; staging registration guards remain in force.
Undecided/outside this contract: production adapter wiring beyond the C4 registration above,
source-shadow scalar rewrite,
typed new-step creation, persisted enabled/notes and wider Saved Rule step vocabulary.
Those operations must remain unavailable/refused until their owners support them.
