# ADR 0086: User scripts in Saved Rules through the staged host

- Status: Proposed
- Date: 2026-11-30
- Scope: 1.3.0 protocol, library and sequence. The owner retired the dormant RuleRun integration and IC YAML format on 2026-12-12.
- Related: ADR 0002, ADR 0081, staged external processor host (#709)

## Context and owner authority

On 2026-11-27 at 07:20 the owner accepted the recommendation to allow scripts in
user Saved Rules: "按照建議" ("Follow the recommendation"). The same decision
changes user-rule blocks into warnings except where no output can be produced:
"擋都改成警告" ("Change blocks to warnings"). At 08:43 the owner chose
"B：只套自訂規則" ("B: apply only to custom rules") for global scripts.

The owner decision of 2026-12-04 supersedes the outside-write warning policy:
pre, post and global results are refused when changed bytes within the common
original/result length lie outside declared work ranges. That decision reopened
the length rule while preserving host behavior for all three phases, including
appended/removed tails and empty results. N-44 (2026-12-16, final section below)
now permits global-script length changes with per-Build confirmation before publication.

These lanes prepare the protocol, user-data stores and dormant sequence only. Existing AGENTS.md, SPEC.md and built-in
processing policy remain unchanged. They must be amended under their own gates
before any production selector enables this path.

## Proposed decision

Application owns the typed user-script request, run-local consent and terminal
outcome policy. Infrastructure extends `StagedExternalProcessorHost` with the
`user-script` protocol. It reuses the existing runner's lifecycle, cancellation,
timeout, bounded streams and cleanup facts, `ExternalStagingDirectory`, `ByteDiff`
and checked range subtraction. No adapter creates a second process runner,
firmware executor, mutation auditor or output publisher.

Scripts operate on work.bin and inspect original input copies. The host verifies
name plus SHA-256, requires explicit approval of its exact hash for each run, stages verified
source, resolves only Python or PowerShell from settings/platform defaults and
launches argument lists. Inputs are never adopted from changed staged copies.

Exit failure, timeout, missing interpreter, incomplete cleanup or unreadable
output/result makes output unusable. In pre, post and global, an outside write
within `work:[0, min(originalLength, resultLength))` returns
`OutputMutationNotAllowed` and no reusable bytes. The audit retains imported
lengths, hashes, ranges, warnings and notes even on refusal; later scripts and
publication stop. Length changes retain the host's warning behavior; the active
global-script Build route requires N-44 confirmation before publishing a changed
final length. Appended/removed tails alone do not cause host refusal.
Built-in processors retain fail-closed write authority.

The coordinating decision of 2026-12-06 requires reliable staged-file custody
for user scripts. On non-Windows platforms, user-script admission returns the
existing `StagingUnavailable` reason before the host discovers an interpreter,
probes its version, starts a script process or publishes output. This applies to
pre/post processor scripts and global scripts, including configured interpreter
paths. The settings catalog is outside this refusal: its discovery may still run
a version-only probe of a configured interpreter, with no staged script. Windows
custody and other external processors retain their existing behavior; Unix
custody is not implemented.

Implementation admission: `UserScriptProcessorAdapter.Admit` is extended as the
single user-script admission owner (`extend-owner`). It reuses the injectable
platform fact in `UserScriptInterpreterResolver` (`reuse`), and the Application
`UserScriptFailureReason.StagingUnavailable` category (`reuse`). No second
platform detector, process runner, custody implementation or publisher is added.
The resolver's custody fact defaults from that platform fact; tests can inject
it independently to exercise Windows custody with unchanged interpreter arguments.

`result.json` is optional, bounded to 64 KiB, strictly typed and rejects symbolic
links/reparse points, unknown and duplicate fields. Script warning annotations
cannot create host changed-range evidence. The [protocol](../user-scripts/README.md)
defines fields, examples, limits and audit behavior.

## User-script environment decision (approved 2026-11-30 00:30)

The owner approved a whitelist for user scripts only. Both the version probe and
script execution use it. Legacy Combiner and the runtime trust probe retain full
inheritance. This environment decision does not accept the entire Proposed ADR
or enable a production user-script selector.

The complete inherited operating-system list is **`SystemRoot`**, copied only
when present in the host process. The table evaluates every candidate against
the shipped examples and the existing absolute-path interpreter resolver. It is
a minimal Windows policy selected by inspection; real-runtime execution remains
a required gate, not a verified compatibility claim.

| Candidate | Needed? | Reason |
| --- | --- | --- |
| `PATH` | No | The host resolves the interpreter before launch and passes its absolute path. Neither example starts a native command. Smoke tests resolve `python`, `pwsh` and `powershell` from the parent's PATH before supplying the child environment. |
| `PATHEXT` | No | Executable names/extensions are resolved by the host; no child shell command lookup is used. |
| `COMSPEC` | No | The runner disables shell execution and neither example invokes cmd. |
| `WINDIR` | No | The Windows loader receives `SystemRoot`; the examples do not read the redundant alias. PowerShell resolves its installation and built-in modules itself. |
| `SystemRoot` | Yes, if present | Retains the Windows loader/side-by-side assembly root required when replacing the environment block. Never fabricated from another host variable. |
| `SystemDrive` | No | Interpreter, staging and Windows root paths are already fully qualified. |
| `TEMP` | Needed, NFC-owned | Always the invocation's run directory, never the host value. |
| `TMP` | Needed, NFC-owned | Always the invocation's run directory, never the host value. |
| `USERPROFILE` | No | Profiles are disabled in PowerShell; examples use staged files and do not need user-profile paths. |
| `LOCALAPPDATA` | No | Interpreter discovery occurs in the host; examples use no per-user application storage. |
| `APPDATA` | No | Examples use neither roaming settings nor per-user modules. |
| `PSModulePath` | No | The PowerShell example needs only installation-provided cmdlets; PowerShell builds its default module search paths. User-supplied module paths must not be inherited. |
| `ProgramData` | No | Neither example reads machine-wide application data. |
| `ProgramFiles` | No | The interpreter is already resolved; neither example locates installed software. |
| `NUMBER_OF_PROCESSORS` | No | Examples perform sequential work; the runtimes can obtain CPU information from the OS. |
| `PROCESSOR_ARCHITECTURE` | No | Executable/runtime architecture is already selected; neither example branches on this variable. |

NFC-owned runtime variables are separate from the inherited OS list:

| Variable | Routes | Forced value |
| --- | --- | --- |
| `TEMP`, `TMP` | Python and PowerShell, including version probes | The host-created run directory |
| `PYTHONUTF8` | Python, including version probes | `1` |
| `PYTHONDONTWRITEBYTECODE` | Python, including version probes | `1` |

No new `NFC_*` variable is needed: `request.json` remains an argument.
`PYTHONPATH`, `PYTHONHOME`, `PYTHONSTARTUP`, proxy settings, tokens and all other
host variables are excluded. Python's `-I` cannot be added to the existing
direct-file invocation: it removes the script directory from `sys.path`, breaking
`from nfc_script import ...`. The host places its embedded helper beside the
verified script in `script/`; normal direct-file execution adds that directory
without any `PYTHONPATH`. Existing interpreter arguments are preserved and the
two forced Python environment settings remain effective. This is environment
minimization, not Python isolated mode or an OS sandbox. Runtime-created defaults
(for example PowerShell's own module path) are distinct from inherited values.

`ExternalProcessStartInfo` accepts an optional complete environment snapshot.
`null` means inherit; a non-null empty dictionary means empty environment. It
copies the dictionary into a read-only view. On Windows names compare ordinally
without case and case-only duplicate input keys are rejected. All previous
four-argument callers retain the null default; only `RunUserProcessAsync` supplies
the whitelist. Process launch remains in `SystemExternalProcessRunner` and
`StagedExternalProcessorHost` retains process orchestration and typed failures.

The architecture guard requires the single allowlist owner at
`src/NvtFwCombiner.Infrastructure/UserScripts/UserScriptEnvironment.cs`.
Under the 2026-12-13 [ADR 0006 amendment](0006-external-combiner-tool-runner.md),
the script host and interpreter catalog supply this snapshot to Core. No NFC
Infrastructure file may manipulate the process environment collection directly.

Implementation admission for `feature/1.3.0/script-env` (R2):

| Existing semantic owner / search | Disposition | Bounded change |
| --- | --- | --- |
| `StagedExternalProcessorHost.RunUserProcessAsync` | `extend-owner` | Pass the user-script environment to both existing runner invocations. |
| `ExternalProcessStartInfo` | `extend-owner` | Optional immutable environment snapshot; no change to prior callers. |
| `SystemExternalProcessRunner.CreateProcessStartInfo` | `reuse` | Retain launch/lifetime ownership and call the policy's apply method. |
| Infrastructure environment override search: none before this lane | `extend-owner` | Add `UserScriptEnvironment` as the host's sole environment policy/adapter, not another runner. |
| Existing Legacy characterization, fake runner and serial process-state collection | `reuse` | Full key/value assertions and explicit null checks. A local restore scope owns the synthetic host secret; no environment scope was found in test support. |

No firmware bytes, expected firmware values, range/order/integrity/support
semantics, profile data, Presentation, workflows or activation policy change.
The host owns build/analyzer execution and independent review for this local
patch; no Git mutation or nested review is authorized in this lane.

## Library, approvals and sequence preparation (2026-11-30)

The sequence lane is based on `feature/1.3.0/script-env` at `7ddbd9659`.
This is an R2 Application/Infrastructure contract extension, with no production
selector, Saved Rule model dependency, firmware/profile edit or output publisher.
The host owns compilation, behavioral execution and independent review of the
local patch; this lane does not commit, run dotnet or start another reviewer.
The ADR remains **Proposed**. Its policy amendments below still gate activation.

Implementation admission for `feature/1.3.0/script-seq`:

| Existing semantic owner / search evidence | Disposition | Bounded extension |
| --- | --- | --- |
| `Application/UserScripts/IUserScriptHost.cs` and `StagedExternalProcessorHost.UserScripts.cs`; no sequence caller in production | `reuse` | `UserScriptSequence` coordinates this port, with rule-neutral mapping/request callbacks. No process lifecycle is duplicated. |
| Former `IUserScriptApprovalStore` and `IUserScriptApprovalRepository` | `reject-duplicate` | Removed by the 2026-12-05 decision; request-local exact hashes are the sole consent authority. |
| `UserScriptIdentity`, `UserScriptRequest`, `UserScriptOutcome`, mutation/execution audits | `reuse` | Keep exact identity, protocol, terminal policy and host-computed mutation facts. The immutable sequence audit copies these facts. |
| `UserScriptIdentity` constructor's plain-name admission | `extend-owner` | Expose the unchanged predicate as `IsValidName` and reuse it for import; no second plain-name validator. |
| Library search in `Application/UserScripts` and `Infrastructure/UserScripts`: no persistent library | `extend-owner` | `IUserScriptLibrary` owns import/read policy; `UserScriptLibrary` owns caller-rooted I/O only. |
| Core `Nvt.Core.IO.AtomicFileWriteScope` (0.9.17), `Files/RegularFileGuard.cs` | `reuse` | Reuse Core guarded platform atomic promotion and NFC regular-file checks; the NFC atomic scope copies are removed. |
| Built-in/profile and IC paths | `reject-duplicate` | No script admission, library dependency or alternate executor is added there. |

### Versioned library and run-local consent

The caller supplies one absolute NFC user folder. No adapter discovers a machine
folder. Imported versions are stored as `scripts/<name>/<lowercase-sha256>`.
The imported name is a plain ASCII filename, at most 120 characters, ending in
`.py` or `.ps1`; the source extension must match. Path segments, device names,
the reserved Python helper name, case-only name aliases, symbolic links and
reparse points are refused. The source bound is **1 MiB**. Read verifies the
complete hash. Import is idempotent for matching bytes and never replaces a
different/tampered version. New content under the same name is a separate hash.

Owner decision of **2026-12-05**: consent applies to this one run only. A script
is admitted only when that run's request lists its exact SHA-256 in
`AllowedScriptHashes`. No saved approval may admit a later run. The former
approval ports, store, read/write operations and JSON schema are removed.
Existing `script-approvals.json` files are never parsed, changed or deleted.
Their presence remains initialization evidence for the existing revision-loss
guard, so an older store cannot reset its catalog revision after ledger loss.

Library and settings mutations hold the persistent `.user-scripts.lock` file
with exclusive sharing across read-modify-write and atomic promotion. The lock
file is never deleted on unlock. Sharing-contention retry uses the injected
`TimeProvider`; other I/O failures are returned immediately. Imports reuse that
lock for case-name admission and the existing temp/flush/atomic writer.

### Sequence and applicability

`UserScriptSequenceRequest` takes initial work bytes, ordered pre/post/global
steps, an exact-identity global skip set, explicit `User`/`BuiltIn` authority,
the existing mapping stage and a typed request builder. The caller supplies
canonical input/region facts appropriate to each current work image; the
sequence does not infer firmware ranges or recreate the mapping engine.

Before any process or mapping stage starts, the sequence reads and snapshots
every applicable source and aggregates all unique hashes missing from the current request in
first-use order. Skipped/inapplicable globals need neither a source read nor
approval. Run order is **pre → mappings → post → global**. Each stage receives
the preceding stage's actual bytes, including an empty or resized work image.
The request builder cannot change admitted identity, phase, number, parameters,
language, timeout or byte snapshots. A malformed builder request is a typed
refusal. Each host invocation independently requires the exact hash in its own request.

Globals use protocol phase `global`; skip matches the exact imported name and
hash. All globals are `NotApplicable` for built-in rules, including Standard,
AB and Replace. A built-in request with local scripts is refused before any
script or mapping. The dormant architecture assertion has a deletion condition:
replace only the no-production-selector assertion when accepted ADR amendments
and a user-rule adapter land; retain built-in/library negative controls.

Cancellation is checked during admission, before/after mapping and between
scripts, and the same token reaches the host during execution. Failure or
cancellation returns no output bytes and preserves earlier audit evidence.
Warnings alone do not make a result unusable: a usable result adopts the actual
work.bin. A write outside the declared range is refused and adopts nothing.
Changed input copies are ignored by the existing host. No new integrity or
warning classifier is added.

### Immutable audit and stable codes

Each planned script has an owned audit entry, including skipped/inapplicable
globals and unstarted scripts after a failure. Dispositions are `NotStarted`,
`Ran`, `Failed`, `SkippedByRule`, `NotApplicable`, `Cancelled`.
Entries contain phase, step number, name/hash, cloned parameters, interpreter
path/arguments/version, exit code, injected-clock duration, bounded stderr,
before/after work SHA-256, original/result lengths and delta, exact changed
ranges, exact outside-write ranges, ignored input slots, warnings, notes and
typed host failure and host outcome kind. Evidence unavailable before/during a cancelled process is
null, never fabricated. Collections are private copies exposed read-only.

Terminal codes are `Complete`, `ApprovalRequired`, `LibraryFailure`,
`ScriptFailed`, `MappingFailed`, `Cancelled`,
`BuiltInScriptsForbidden`, `InvalidStageRequest`. Only `Complete` carries bytes.
Storage failures are `InvalidName`, `NameCaseConflict`, `UnsafePath`, `TooLarge`,
`NotFound`, `HashMismatch`, `Unavailable`. `InvalidApprovalDocument` remains a
reserved legacy enum member for Presentation compatibility and has no producer.
The code-coverage contract tests enumerate every terminal, storage, audit and
warning code; behavioral tests exercise order, skips, failures and storage
refusals. The dormant RuleRun integration below retains the typed report.
The reserved `run` command was removed before it was ever routed.

## Required policy amendments (quoted proposed text; not applied)

Replace this AGENTS.md text:

> General Merge/Replace compile explicit mappings into the same operation model;
> arbitrary scripts and per-run executable paths are forbidden.

with:

> General Merge/Replace compile explicit mappings into the same operation model.
> User Saved Rules may additionally reference imported Python or PowerShell
> scripts by name and SHA-256 through the staged user-script protocol in ADR
> 0086, after explicit approval of the exact hash. IC files, built-in profiles
> and built-in rules cannot reference user scripts. Per-run executable paths
> remain forbidden; interpreter paths come only from settings or platform
> defaults. Global scripts apply only to user rules.

Replace this AGENTS.md text:

> The host diffs before/after bytes and rejects writes outside declared ranges.

with:

> The host independently diffs before/after bytes. Built-in processors reject
> writes outside declared ranges. For user Saved Rule scripts in pre, post and
> global, outside writes within the common original/result length refuse the
> result with no reusable output while retaining the host audit. Length changes
> keep their existing warning/delivery behavior and remain an open owner
> decision; appended/removed tails alone do not refuse output. Input-copy changes
> are ignored and reported. Process failures or unreadable output/result cannot
> produce usable output.

Retain SPEC.md 15.6's current exclusion:

> Loading executable IC plugins, arbitrary scripts, or dynamic assemblies from
> an IC bundle.

Add this text immediately after it:

> User Saved Rule scripts are a separate, explicitly approved user-data route
> governed by ADR 0086. They cannot be supplied by IC bundles, IC file presets
> or built-in rules. Their staged protocol, warning policy and limitations do
> not relax built-in processor authority.

Integration must also reconcile the affected Infrastructure instruction and
other direct script exclusions in SPEC.md with the accepted exception. This
proposal does not edit or waive any of those authorities.

## Consequences and alternatives

An OS sandbox is out of scope. NFC cannot prevent network or arbitrary filesystem
access; user confirmation must disclose this before activation. Helper access
rules provide convenience only. Script signing, a marketplace, bundled user
interpreters and arbitrary executable languages are excluded.

The earlier outside-write warning policy is superseded by the 2026-12-04
refusal decision. Extending refusal to length changes would settle an open owner
question and is excluded. Launching scripts from a second host would duplicate
process and audit ownership. Allowing scripts in trusted IC data would cross the declared trust
boundary. All are rejected.

This protocol adds no support claims, firmware algorithms, profile facts, output
naming rules or UI behavior. Existing CRC/Legacy routes are unaffected. Future
rule integration must supply canonical facts and use this host and the prepared
library/settings stores, present warnings/audit evidence, and respect global
ordering/skip settings without adding another execution model.

## Historical RuleRun integration (2026-11-30)

The following proposal describes the retired service in [ADR 0087](0087-one-rule-run-service.md).
It never activated a production route. [Saved Composition Rule v2](../contracts/saved-composition-rule-v2.md)
supports inspection only and has no script steps.

| Existing owner | Disposition | Extension |
| --- | --- | --- |
| `RuleRunApplicationStages.ExecuteAsync` | `extend-owner` | User-only sequence with `CompositionEngine.ExecuteAsync` as its single mapping callback; preserve the no-script path. |
| `UserScriptSequence` and staged host | `extend-owner` / `reuse` | Per-slot pre copies and request-local consent; retain host process, hash, diff and cleanup ownership. |
| `IcRuleRunAdapter` | `extend-owner` | One request builder projects compiled geometry and canonical fields, delegating scalar decoding to `FirmwareMetadataField.TryDecode`. |
| `UserRuleCheckClassifier`, saved check policy | `extend-owner` | Consume host findings directly; evaluate supported final checks after the last script. |
| `RuleRunRequest`, `RuleRunReport` | `extend-owner` | Run-local exact-hash consent and an optional script audit. |
| Built-in/IC/production composition roots | `reject-duplicate` | No script dependency or registration is introduced. |

The retired YAML format supplied positional phase defaults.
Pre scripts replace only their explicitly selected invocation-local
input slot. Original snapshots remain immutable and are what `inputs/` copies
describe. If a pre result changes length, the same adapter/compiler recompiles
input geometry before the single mapping execution. Post/global scripts adopt
the current output bytes, including length changes.

All applicable sources and request-local hash grants are checked before any process and the
mapping callback. `RuleRunRequest.AllowedScriptHashes` grants consent for this
run only. Saved approvals never admit a run
(owner decision 2026-12-05). `ConfirmAll` cannot
grant script execution. Missing consent returns one `ConfirmationRequired`
with each applicable name and SHA-256; skipped globals need no approval.

The request builder uses compiled source-read/clone ranges for pre allowances
and compiled output-write ranges for post/global allowances. It projects only
the current work space as protocol `work`, clips declared facts to the current
length, and never expands allowance to match observed script changes. Static
scalar locations use existing checked region resolution and Domain decoding.
Unsupported/dynamic locations or decoders remain declared fields with null
location/value; no new marker decoder or firmware algorithm is invented.

Check runs after the final usable script. Outside writes within the common
length are refused before Check. Tail-only outside ranges, changed lengths,
ignored input-copy edits and script messages keep their existing warnings in
the classifier; that historical integration did not decide length authority.
N-44 below now governs global-script Build publication. Known final integrity mismatches or carriers made unreadable by a length change
are warnings; unavailable coverage
or unsupported calculators remain typed refusals. The existing pure calculator
owns checksum/digest bytes. Explicit validation requirements retain their
declared severity and supported evaluators. Unsupported final-output
requirement types return `rule.saved.check-not-supported`; they cannot pass
through the input-only uniform evaluator.

The service sets `RuleRunReport.UserScripts` only when applicable declarations
exist, including skipped globals. It records the complete host audit and
`ProcessedByUserScript` without changing output names. A no-script run leaves
the audit null. Failed sequences retain
completed and failing audit entries without usable bytes or publication.

The service's existing generation/adoption gate also cancels a superseded run's
token. The sequence checks it before mapping and each host invocation; the host
checks it before every runner call, including the probe-to-script boundary.
Publication retains the existing generation gate and atomic writer. Per-script
staging lifetime remains owned by `ExternalStagingDirectory`.

Removed dead behavior: the adapter's unconditional script refusal, the
binder's built-in cast over script steps and the CLI reserved-grant refusal.
The obsolete reserved-grant test is replaced by actual transient-consent tests.
Compatibility sequence callbacks still have callers and are retained.
Production not-registered guards remain; exact adapter allowances and built-in
negative controls are extended. No AGENTS/SPEC amendment or activation waiver
is implied.

## Verification and activation gates

- Fake-process tests cover timeout, exit failure, cleanup failure, missing
  interpreter, exact outside ranges, length changes, bounded/typed JSON, input
  mutations and run-local hash consent. No installed interpreter is needed for unit tests.
- Architecture tests reject script references in built-in definitions and include
  negative controls proving the detector catches violations.
- Python helper and both executable examples need real-runtime smoke execution.
- `test_user_script_environment.py` reuses the complete example/helper assertions
  with the whitelist and staged helper layout, checks the exact Python child
  environment and forced settings, and proves why `-I` breaks the helper import.
  Run Windows PowerShell as well as the preferred PowerShell when installed.
- Fake-runner tests compare the complete probe/script key sets and values for
  both languages and all three phases with a synthetic secret in the host.
  Legacy characterization requires a null override and unchanged inheritance.
  Snapshot, empty-override, Windows case and duplicate-key tests are required.
- The lane's test-area preflight found no user-level `NFC_TEST_AREA_ROOT` and
  stopped before starting any test. Process-level configuration was not used as
  a substitute. No C# build/test, Python example or whitelist smoke ran here.
- Required review: independent R2 architecture/contract review, affected tests,
  scoped Polytail and the host's build/analyzer checks. This Proposed ADR and
  unexecuted tests do not certify integration or release readiness.

## Customized Merge Build activation (owner-authorized slice, 2026-12-16)

The owner-authorized activation covers Customized Merge Build in the GUI and CLI.
It reuses the run preparation, catalog, sequence, staged runner, progress and output
publication owners. The existing Build Settings dialog lists exact names and hashes,
warns that scripts are not sandboxed, and requires explicit consent for each Build.
Cancel or missing consent executes nothing; a settings revision change refuses the
attempt. Consent is never stored. No globals means no script intent. Preview and
other workflows retain their existing paths; Skip is a subsequent UI slice.

N-44 owner decision (2026-12-16): global scripts may change the output length.
When the final script output length differs from the mapping output length, the
existing Build Settings modal warns with both lengths and requires confirmation
before publication. Missing confirmation or Cancel publishes nothing and leaves
no output file or bundle. Equal lengths require no additional step. This grant is
per Build and is never stored. Final validation, range auditing and the existing
atomic publisher remain authoritative; scripts are not rerun to confirm publication.
The CLI uses the same preparation, sequence, runner and publication owners.
Configured globals require `--allow-global-scripts` on each `customized-merge build`
invocation. Without it, the CLI lists every script name and SHA-256, names the flag,
exits non-zero, starts no script and publishes nothing. If final and mapping lengths
differ, publication additionally requires `--allow-script-length-change`; otherwise
the CLI reports both lengths and the flag, exits non-zero and publishes nothing.
Both flags are invocation-local and never stored. No globals retains the existing
CLI bytes and messages. Preview and other CLI workflows do not acquire script intent.
This decision does not accept any other Proposed policy in this ADR.

N-45 backend (2026-12-18, no new policy): the existing exact-identity skip set is now
reachable from a Build. Preparation, the accepted execution request and the run carry
it per run, and the CLI exposes it as `--skip-global-script <name>=<sha256>`. A skip
removes the consent requirement only for that exact name and hash. It is not stored by
any of these owners.

N-121 (owner decisions 2026-12-18 and 2026-12-23): a Saved Rule 3.0 may store the
skips in the optional `skippedGlobalScripts` field. NFC 1.3.0 refuses a file that
has it. [Saved Rule 3.0](../contracts/saved-composition-rule-v3.md) defines the
field, what a Build takes from it and what Save writes. Consent is still never stored.
Existing named-artifact examples are reused.
