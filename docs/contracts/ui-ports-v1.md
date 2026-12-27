# UI data ports v1

Status: Application contracts for the 1.3.0 UI. C4 catalog and interpreter settings
have production storage and Desktop registration. Customized Merge Build collects
run-local consent through the existing Build Settings dialog and forwards the
confirmed hashes and revision to the existing sequence. Other staged surfaces retain their
section-specific implementation boundaries.
Admission: R2; base trunk `1.3.0`, lanes `nfc-ui-ports`, `nfc-scrport` and `nfc-inxports`; primary agent owns the added Application contracts,
UiPorts fixtures, scoped architecture guard and this document. The host owns
compilation, contract/architecture tests and independent contract review.
The original port lanes changed no firmware behavior. The owner-authorized Build
activation described below allows consented global scripts to modify declared work
ranges and, after per-Build confirmation, output length. Profiles, support, naming
and integrity retain their existing owners.

## Shared messages and invariants

`UiPortMessage` contains a localization code plus immutable `Application.UiPorts.RuleValue` arguments.
No message text is parsed. Collections are non-default
immutable collections; snapshots are replaced whole. Adapters perform IO, preserve
last-good state on failure, and translate existing owner results without revalidating
their semantics. Undefined enums and unsupported edits are typed refusals.
Expected cancellation of a method declared here is a refusal, not a successful write.
Members inherited from `IUserScriptLibrary` keep their
existing behavior: an adapter throws `OperationCanceledException` there. A cancelled catalog call is
Refused with `Unavailable`.

## C3: rule row type (removed)

The Saved Rule file lifecycle and step editing ports were removed in 1.3.0 (v3 item 18).
The row projection types (`RuleRunStepKind`, `RuleRunStepComparison`,
`RuleRunStepCondition`, `RuleRunStep` and `RuleRunHandle`) were removed with Saved Rule v1
YAML (v3 item 27). No UI port exposes a rule row.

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
`UserScriptRunPreparationRequest.AllowedScriptHashes`. Import and settings writes never approve.
The persisted approval ports and operations are removed. Legacy approval files
are left untouched and cannot admit any run. Script preparation returns every
missing name/hash together before execution.
`Application.UserScripts.UserScriptRunAudit` retains all existing warning enums, regions/ranges, lengths,
script-authored messages and skip/applicability dispositions. Translate host warnings
from enum plus audit facts; render script-authored text as data, never parse host prose.

### Customized Merge Build preparation and consent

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
interpreter per language. A selected script without one returns `InterpreterNotFound`.
The preparation's `Choices` retains skipped scripts for Build settings and marks
changed [saved skips](saved-composition-rule-v3.md#skipped-global-scripts) with
an undecided `Run`. The screen requires a decision before accepting consent.
`Confirmation` carries `Application.UserScripts.UserScriptConfirmations` with every missing
`UserScriptConfirmation("rule.script.approval-required", Subject) { Sha256 }` at once.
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
there is no physical region or field inference. N-44 owner decision (2026-12-16)
permits global scripts to change length. After final validation and before any
publication, the run service compares the mapping output length with the final
script output length. Different lengths require the request-local
`ConfirmScriptOutputLengthAsync(mappingLength, outputLength, cancellationToken)`
decision forwarded from `AcceptedCompositionExecutionRequest` to `CompositionRunRequest`.
The existing Build Settings modal shows both lengths and Confirm/Cancel, with no
second executor or publisher. Missing confirmation or Cancel returns
`composition.script.output-length-changed`, publishes nothing and leaves no output
file or bundle; cancellation uses the existing run lifetime. Confirmation publishes
the already executed final bytes without rerunning scripts. Equal lengths never
invoke the callback. Length consent is never persisted or reused by another Build.

A new Build collects consent again. The screen stores no consent, passes no executable
path and classifies no error text. Desktop passes the preparation port from the same
catalog. Build Settings shows
the exact names and SHA-256 values plus the script risk notice; an unchecked
consent box disables confirmation. Cancel starts no script. Opening another Build
clears consent. Preview remains outside this slice. The CLI's
`customized-merge build` prepares through the same port and passes the confirmed
hashes and revision only when `--allow-global-scripts` is present. Without it,
the CLI lists every unskipped script name/hash and the required flag, exits non-zero, runs
no script and publishes nothing. The shared publication gate requires
`--allow-script-length-change` when lengths differ; missing confirmation reports
both lengths and that flag, exits non-zero and publishes nothing, even when a JSON
report was requested. These flags grant consent only for this invocation and are
never stored. CLI and GUI share sequence, runner and publication owners.
N-45 backend: `UserScriptRunPreparationRequest` and `AcceptedCompositionExecutionRequest`
gain `SkippedScripts`, exact name/hash identities for this run only. A skipped global
stays in `UserScriptRunPreparation.Globals` so the audit lists it as `SkippedByRule`,
but it is excluded from `ConfirmationRequired` and from the check that an interpreter
exists for its language, and the sequence neither reads nor runs it. A configured
interpreter that fails its probe still refuses the catalog read. A skip never matches
another hash or name, so it does not grant consent to a changed script. When every
configured global is skipped, preparation returns `Ready` with a non-empty `Globals`.
A caller that sends no script request then runs no script and gets the same bytes. It
passes the revision and the skips only to get the audit and the stale-settings check.
Persistence of the choice is a separate decision and is not part of this port. The CLI
accepts `--skip-global-script <name>=<sha256>` (repeatable) on `customized-merge build`
and the Saved Rule `run` command. It exits with a usage error when a skip names no
configured global, because a stale skip must not let `--allow-global-scripts` run that
script. It is invocation-local like the two consent flags. A Saved Rule may store
skips of its own; see [Saved Rule 3.0](saved-composition-rule-v3.md#skipped-global-scripts).
An empty global list sends no script intent and preserves the original run path.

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

`UserScriptCatalog` implements the catalog, interpreter settings and run preparation
ports. `CompositionHostServices` exposes the same instance through all three, and
Desktop supplies them to `PresentationHostServices`. The interpreter recovery screen
remains the settings owner. Composition creates the existing `UserScriptRunner` with
current stored interpreter settings and reuses the existing process runner. It checks
the consent revision again through preparation before mapping or script execution.
Construction does not read or create the store. Tests use isolated local state.
Catalog registration alone grants no execution consent.

## C5: generic vendor options

Owner approval: 2026-12-02; [ADR 0092](../adr/0092-generic-vendor-options-port.md)
replaces the footer-only selection design before any production implementation.
Port: `IVendorOptionsSession` (`Vendors`, `SelectedVendor`, `Capabilities`,
`SetToggle`, `SetChoice`, `BaseFooter`, `SetBaseFooter`, `DisableFooter`,
`EffectiveFooter`, `ResolvedFooter`, `OutputLength`, `GetOutputLength`,
`Problem`, `Changed`).
The dialog, synthetic fake and production vendor session consume this contract.

`VendorChoice(Id, Kind, DisplayName)` publishes literal names in `VendorKind`
order (`PanelMaker`, `Tier1`, `Oem`), preserving data order within each group.
`Vendors` is owned and read-only. It is empty when the IC/mode declares no vendor
capability; temporarily unavailable vendors remain listed. Presentation omits
empty group captions and does not sort or filter the list. `SelectedVendor`
accepts a published value or null (None). None activates no capabilities;
it does not turn off a footer proposed from an input. Selection writes
immediately. A new
session, IC or mode starts with no vendor selected; selection is never persisted.
Switching vendors retains their settings within the current context.

`BaseFooter` is the footer an accepted input brings, or null without one. In
CtrlRAM Replace it is the Base inspection's `ReferenceFooter`. In Standard and
AB Merge it is the footer of the deciding input: DP, or TP when DP has none, and
only with method 0x0 on a route that declares its vendor. Customized Merge has
none. See [ADR 0103](../adr/0103-merge-input-footer-proposal.md).
`SetBaseFooter` publishes observation changes through `Changed` without changing
the independent `DisableFooter` choice. New vendor sessions default
`DisableFooter` to false (Append footer on). Capture it in
`AcceptedCompositionExecutionRequest.DisableFooter`: true skips explicit intent
and Base fallback, leaving the complete payload without a footer, footer
mutation or filename mark. False retains explicit `FooterIntent` first, then
the Base footer fallback. Another method chosen on the Base's own footer is
explicit intent without the enabled toggle. `EffectiveFooter` is that result:
null when `DisableFooter` is true, else `FooterIntent`, else `BaseFooter`.
Standard and AB Merge pass `EffectiveFooter` as the request's `FooterIntent`;
execution and the CLI have no Merge input fallback. Only the switch
(`DisableFooter`) turns off a footer proposed from an input. Selecting vendor
None keeps it, in Merge and in CtrlRAM Replace. Saved Rule and run-report
schemas are unchanged.

`ResolvedFooter` is the declared definition of `EffectiveFooter`, or null without
one. Delivery compares a file name with its suggestion before this footer marks
the name, so the mark never counts as a user edit in the report.
`GetOutputLength` returns the finished length of any FlashCode payload under the
current settings, including a separately delivered A FlashCode.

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
claim Golden certification. Production footer projection takes this flag from explicit
IC/workflow/method combinations in `catalog/vendor-options.yaml`; only NT51929
Standard Merge/checksum32 has direct byte evidence. Every other combination is
unverified, including those covered only by synthetic calculations. See ADR 0100.
Choice lists are complete, owned, read-only and in declared order.

`SetToggle(capabilityId, settingId, value)` and
`SetChoice(capabilityId, settingId, value)` immediately assign the selected
vendor's published setting. Unknown, unavailable or read-only targets refuse
without changing accepted values. A choice accepts an exact published Value or
null; a foreign value refuses with `Problem`.

The shared `VendorFooterOptionIds` identify TypeId `appended-footer`, TitleKey
`vendor.append-footer`, toggle `enabled` and choice `method`. Footer switches
start off in each new context; `BaseFooter` offers its own switch, which starts
on. The method defaults to the published `checksum32`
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
C5 fakes reuse `TestEventPublisher`; the architecture guard rejects copied
observer dispatch and direct Presentation access to footer calculators/builders.

## Evidence and remaining work

Use a fake when a test needs a controlled dependency. Reuse existing fixtures and
contract tests. The existing C4 contract suite lives in
`tests/NvtFwCombiner.Application.Tests/UiPorts`, and C5's suite lives in
`tests/NvtFwCombiner.Bootstrap.Tests/UiPorts`; fixture drivers arrange real sources
and failures when an adapter runs the same suite. The existing C4 fakes
include empty, normal, each refusal and 500-row data; C5 uses synthetic
vendor/capability publications, including empty and missing-default cases.
The existing fakes are not production implementations.
The existing Presentation architecture guard is extended with forbidden owner symbols
and negative controls; staging registration guards remain in force.
Undecided/outside this contract: production adapter wiring beyond the C4 registration above,
source-shadow scalar rewrite.
That operation must remain unavailable/refused until its owner supports it.
