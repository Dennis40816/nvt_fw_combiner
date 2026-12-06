# User-script protocol (draft for 1.3.0)

Customized Merge accepted sessions select ordered global scripts through the
existing composition planner/executor. Bootstrap registers preparation, the
sequence and the staged host. Each attempt forwards its own consent hashes and
confirmed settings revision. Each invocation checks that revision when it reads
its interpreter settings. A mismatch found there refuses with `StaleRevision`
and publishes nothing. No check follows the read of the last invocation, so a
later settings change does not refuse that run. For a fresh attempt, an observed
empty global list retains ordinary execution without a writable settings lock or
revision ledger. An unreadable list still refuses. A retry with a confirmed
revision still checks that revision, including after the globals are removed.
[ADR 0086](../adr/0086-user-scripts-in-saved-rules.md) remains Proposed for the
broader Saved Rule integration.

Built-in profiles, IC file presets and built-in rules cannot reference scripts.
Globals run after Customized Merge mappings or dormant user Saved Rule mappings.
The dormant RuleRun adapter now connects the existing Application sequence,
mapping executor and Infrastructure stores. It implements ordering, exact-hash
approval, skips, CLI consent parsing and optional report audit. The separate
RuleRun production route and settings/import UI remain integration work.

## Staging and invocation

The host creates a new private staging folder for each invocation. RuleRun uses
`CompositionExecutionExperience.CreateRunId`: the injected UTC timestamp plus a
per-run GUID from its script-source port, followed by the step number. Independent
services sharing a staging root and directories left by killed runs cannot reuse
one generation-based name. Tests inject the nonce through the adapter.

The invocation contains:

```text
work.bin
inputs/<slot>.bin
script/<imported-name>.py or .ps1
script/nfc_script.py                 # Python helper
request.json
result.json                         # optional, written by the script
```

For a pre step, work.bin contains the selected input-slot copy. For post and
global steps it contains the current image. Each inputs file is an original
input copy. Treat copies as read-only: changes, deletion or replacement are
ignored and reported. The host never supplies original input or final output
paths to scripts. It returns bytes for later atomic publication by the existing
output owner and cleans up its staging folder.

The working directory is staging. The host launches an executable and an argument
list. Python receives the staged source path and `request.json`. PowerShell
receives `-NoLogo -NoProfile -NonInteractive -File`, the staged source path and
`request.json`. Paths with spaces remain single arguments. PowerShell profiles
are disabled; execution policy is not bypassed.

Settings may supply one absolute interpreter executable path per language. With
no setting, Windows uses `py -3` for Python and prefers `pwsh`, falling back to
Windows PowerShell 5.1. Other systems use `python3` and `pwsh`. NFC does not ship
an interpreter for user scripts. The bundled CRC worker is separate. A version
probe uses the same runner before the script and records the observed version.

User-script probes and execution use the minimal environment in
[ADR 0086](../adr/0086-user-scripts-in-saved-rules.md#user-script-environment-decision-approved-2026-11-30-0030):
only an existing `SystemRoot` is inherited. NFC sets `TEMP` and `TMP` to the run
directory; Python also receives `PYTHONUTF8=1` and
`PYTHONDONTWRITEBYTECODE=1`. No host Python path/home/startup, module-path, proxy
or token variables are inherited. The helper is imported from beside the staged
Python source; `-I` would remove that import path and is not used. Legacy Combiner
continues to inherit its environment. Windows runtime smoke verification of the
minimal list is still required before activation.

## request.json

UTF-8 JSON, protocolVersion 1:

```json
{
  "protocolVersion": 1,
  "ic": "SyntheticIC",
  "rule": {"id": "demo-rule", "fileName": "demo-rule.json"},
  "step": {"number": 0, "phase": "post", "parameters": {}},
  "regions": [
    {"name": "demo", "addressSpace": "work", "start": 0, "end": 4, "access": "write"}
  ],
  "fields": [
    {"name": "demo.version", "range": {"addressSpace": "work", "start": 0, "end": 1}, "value": null}
  ],
  "inputs": [
    {"slot": "dp", "path": "inputs/dp.bin", "length": 3,
     "sha256": "039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81"}
  ],
  "writable": [{"addressSpace": "work", "start": 0, "end": 4}],
  "outputKeyword": "work",
  "outputLength": 4
}
```

`step.number` starts at zero. `phase` is `pre`, `post` or `global`. Parameters
are a rule-supplied object. Regions and fields are caller-declared IC facts.
Region access is `write`, `read-only` or `hidden`; hidden is a helper visibility
rule, not a confidentiality boundary. Field values are decoded JSON values;
null means unavailable. An unavailable or unsupported field location is also
null; it is never guessed from a marker, filename or hash. Input length and lowercase SHA-256 describe the original
copy. `outputLength` is the initial work.bin length. `outputKeyword` is always
`work`, the sole keyword exposed by the Application request and host serializer.

Every range names its address space and is half-open: `[start, end)`. This
version accepts only `work` ranges. Writable ranges are the caller's declared
union; the host never infers them from an IC, filename, hash or script message.

## result.json and outcomes

Exit 0 does not bypass host checks. Any non-zero exit, timeout, missing interpreter,
incomplete cleanup, missing/unreadable work.bin or unreadable result.json makes
output unusable. No partial bytes are returned. Missing result.json is valid
and means no extra messages.

When present, result.json must be a regular UTF-8 JSON object of at most 65,536
bytes (64 KiB), including whitespace. Symbolic links and reparse points are
rejected. Unknown or duplicate properties, wrong types, null arrays and invalid
ranges are rejected. Arrays may be omitted and default to empty.

```json
{
  "warnings": [
    {"message": "Inspect this region.", "region": "demo"},
    {"message": "Inspect these bytes.", "range": {"addressSpace": "work", "start": 0, "end": 1}}
  ],
  "notes": ["Report-only text."]
}
```

A warning has a non-empty message and optionally one known region **or** one
checked work range. Notes are strings. Script ranges annotate warnings only;
the host computes mutation ranges independently.

For pre, post and global scripts, a host-observed changed byte outside the
declared writable union within `[0, min(originalLength, resultLength))` in
`work` refuses the entire result with `OutputMutationNotAllowed`. No bytes are
returned for reuse, later scripts do not run, and RuleRun publishes no output.
The refused audit retains both lengths, hashes, exact changed/outside ranges,
warnings and notes (owner decision of 2026-12-04).

The length rule is unchanged and remains open for owner decision. Longer,
shorter and empty work.bin results retain their existing warning and delivery
behavior in every phase, including global. Appended or removed tails alone do
not cause refusal; a simultaneous outside write within the common length does.
The report gives old/new lengths and exact uncovered changed ranges. A removed
tail uses original work addresses; an appended tail uses resulting work
addresses. Missing work.bin remains unusable. Input-copy changes are never
adopted.

The script timeout defaults to 60 seconds and accepts 1 through 600 seconds.
The same bound applies separately to interpreter probing. The shared runner
handles cancellation, bounded captured output and process-tree termination.
ADR 0081 describes cleanup observations: they do not prove that every detached
descendant has stopped.

## Identity, approval and audit

Import stores script source in user data. Rules reference imported name plus
SHA-256. Before any process starts, the host verifies source bytes and requires
that exact hash in the current request's `AllowedScriptHashes`. A missing hash
returns `ApprovalRequired`; saved approval never admits a run. The owner decision
of 2026-12-05 applies consent to this run only, even when the next run uses
identical bytes. The dormant CLI accepts repeatable `--allow-script <sha256>`:
exactly 64 hex characters, with case-insensitive input normalized to lowercase.
Prefixes, whitespace and other forms are refused. Missing confirmations include
each name/hash and the exact `--allow-script` argument to add. `--yes` does not
approve scripts.
GUI confirmation and production command dispatch remain integration work.

Evidence records script identity, exact interpreter path/arguments, observed
version, phase/step, parameters, exit code, duration, final 4 KiB of UTF-8 stderr,
work hashes and the independent mutation audit.
No filename marker is added.

## Library and global script sequence

Import copies a regular `.py` or `.ps1` file into the NFC user folder selected
by the caller, as `scripts/<name>/<sha256>`. Source files are bounded to 1 MiB.
Names cannot contain path segments or differ only in case from an imported name.
Links/reparse points are refused. Read verifies the full hash; a changed version
is imported under a new hash and requires a fresh confirmation.

Persistent approval storage and its schema/read/write APIs are removed. Existing
`script-approvals.json` files are never parsed, rewritten or deleted. Their
presence only preserves the existing catalog revision-loss protection for older
stores; it cannot grant consent or mark catalog entries approved.

For a user rule, the sequence runs ordered **pre scripts → mapping steps → post
scripts → global scripts**. Each script receives the actual preceding work bytes.
RuleRun supplies independent original input slots. Every pre step explicitly
names its slot; its result replaces only that slot for mapping and later pre
steps on the same slot. The existing compiler rebinds changed lengths before
mapping; the existing engine executes once. `inputs/` continues to describe
original snapshots. The compatibility single-image sequence callback remains
available for existing callers. The complete applicable source/approval list is checked
before the first process starts; the result lists all missing hashes together.

Global scripts are configured by the caller in their declared order. A rule's
skip set contains exact imported name/hash identities. Skipped globals are not
read or executed but remain in the audit as `SkippedByRule`. Changing a global's
hash makes it a new identity, requiring approval and a new explicit skip if
desired. Global invocations use `step.phase: "global"` in request.json.
For every built-in rule, including Standard, AB and Replace, globals are recorded
as `NotApplicable` and start no process. Built-in local scripts are refused.

Failure or cancellation returns no final output, retaining the audit of completed
scripts and the failing/cancelled step. Warnings permit the sequence to continue.
The per-script immutable audit preserves interpreter/version, parameters,
exit/duration, complete host mutation facts, length change, before/after work
hashes, ignored input-copy changes, warnings and global skip/applicability.
The unversioned CLI JSON adds an optional `userScripts` block with `steps`
and `processedByUserScript`. Each step includes identity, phase/slot/number,
disposition, parameters, interpreter path/arguments/version, exit code, duration,
before/after work hashes, both lengths and delta, exact changed/outside ranges,
ignored input copies, warnings, notes and bounded stderr. Report enums use their
declared names (`Pre`, `Post`, `Global`, `SkippedByRule`); protocol phases stay
lowercase. No-script runs omit this block and retain the exact previous JSON.
Failed and cancelled RuleRun results retain the completed and failing/cancelled
script audits without partial output, including mapping exceptions after pre
scripts. Library failures retain the exact imported name in `subject`
and the typed `storeFailure`; RuleRun script issue codes use kebab-case suffixes.
A new run isolates exceptions raised by the old run's cancellation observers.
A caller cancelled while waiting for publication does not wait for another run's
commit. Disposing the service stops new requests and retires its gate after
in-flight runs finish without replacing their results.

The saved-rule [v1 contract](../contracts/saved-rule-v1.md) defines script fields
and positional phase defaults. All pre scripts precede mapping; post and global
scripts follow it. The final Check stage consumes host warnings and evaluates
supported integrity/validation checks on the final bytes. Known integrity
mismatches and carriers lost to a length change warn; unsupported calculators or
coverage are refused before any applicable user-script process, including its
interpreter probe. All-skipped sequences use the same integrity behavior as a
rule without scripts. Only canonical `map` regions enter the protocol; operation
carriers without access are excluded. After the host range refusal gate,
admitted script writes pass through the same classifier admission and restricted-region/integrity policy as mapping
writes, using their named input or output address space. Cancellation or a
newer run stops subsequent processes and publication. The staged host retains
cleanup ownership for each invocation.

**NFC cannot stop scripts from accessing the network or other files, starting
processes or writing outside staging.** Staging, hashes and approval are not an
operating-system sandbox. Approve only source you trust.

## Helpers and examples

The staged `nfc_script` Python module provides `region(name)` (bounded memoryview,
read-only when declared), `field(name)` (decoded value or None),
`input_bytes(name)` (immutable original input bytes), `output(name)` (a
fixed-length memoryview of the current work image), `warn(message, region=None)`
and `save()` (work.bin and result.json). Scripts can
bypass these conveniences; the host still audits work.bin.

[Python example](example.py) and [PowerShell example](example.ps1) modify one
synthetic byte in a writable `demo` region. The Python example reads
`demo.version`. These are examples, not built-in firmware rules.

### Customized Merge global example

[`customized-merge.py`](customized-merge.py) reads the original `payload` input
by binding name, reads the already built image by the output keyword `work`,
and XORs two bytes in the declared writable `work` range `[2, 4)`. Its indexed
writes keep the image length. Import this file through the existing script
library, select it as a global script and confirm its exact hash for that run
for each attempt. `CustomizedMergeScriptRouteTests` exercises an accepted session
through the Bootstrap run service with installed Python, including consent,
publication, stale revisions, interpreter recovery and outside-write refusal.
Presentation consent/recovery dialogs remain a separate integration step.

Names are exact and case-sensitive:

- **Original input:** `input_bytes("payload")` looks up `inputs[].slot` and reads
  that entry's staged `path`. For a Customized Merge mapping, use its existing
  retained planner `InputArtifactBinding.BindingId`, which is the row's
  `MappingId` (for example, `payload`). Accepted-session execution also creates
  runtime bindings keyed by address space; script requests reuse the retained
  `GeneralExecutionPlan.InputBindings` to preserve the original mapping names.
  The planner's separate source address-space name is
  `<MappingId>-input` (for example, `payload-input`); it is **not** the binding
  name. Neither the selected filename nor a guessed firmware type is a binding.
  See [General Merge mapping construction](../../src/NvtFwCombiner.Infrastructure/Composition/BuiltInGeneralAuthoringPlanner.GeneralMerge.Mapping.cs).
  The route must supply accepted original snapshots with those binding names as
  protocol slots. The helper reads the staged originals, not modified pre-step
  bytes or the selected file's host path.
  Slot names retain their exact spelling and must satisfy the existing plain
  ASCII, 120-character and case-insensitive uniqueness checks. An unsupported
  binding is named by `composition.script.input-binding-unsupported` before
  consent is requested; the route never renames or normalizes a binding.
- **Built output:** `output("work")` exposes the current `work.bin` buffer used
  by the existing protocol. `work` is its only output keyword, declared in
  `outputKeyword`; the host transmits no product-name dictionary or `flashcode` alias. The helper does not
  invent one from regions, filenames or IC facts. The returned view reads and
  edits the same buffer that `region()` and `save()` use. It cannot resize that
  buffer, but it does not constrain writes to `writable`; the host independently
  refuses changed bytes outside the declared union. Raw file writes still have
  the existing, unresolved length policy.

An unknown input raises `KeyError: 'Unknown input binding: <name>'`; an unknown
output raises `KeyError: 'Unknown output keyword: <name>; expected work'`.
The example stops without saving when a lookup fails. A non-zero process exit
makes the host result unusable.

For the synthetic fixture, original `payload` is `10 20 30 40`, the built image
is `A0 A1 01 02 A4 A5`, and the complete expected result is
`A0 A1 11 22 A4 A5`. The host must declare `writable` as
`[{"addressSpace":"work","start":2,"end":4}]`. The test checks the whole image,
unchanged original, unchanged length and exact changed offsets, using a real
Python process and the existing minimal child environment. It also checks
unknown names, immutable input bytes and rejected view resizing. Host refusal
of an outside-range write remains covered by the existing host tests; this
Python test does not impersonate the host audit.

After loading the fixed NFC test-area environment, run:

```text
python -B -m unittest discover -s tests/scripts -p test_customized_merge_script_example.py -v
python -B -m unittest discover -s tests/scripts -p test_user_script_examples.py -v
python -B -m unittest discover -s tests/scripts -p test_user_script_environment.py -v
```

The Python example uses the test process's interpreter. PowerShell uses pwsh or
Windows PowerShell when available; its test explicitly skips locally when neither
exists and fails on CI if PowerShell is missing.
Host integration must run both examples with installed runtimes before claiming
both languages. C# protocol unit tests use a fake runner. The Customized Merge
route integration tests require installed Python and Windows staged-file custody;
they use the production process runner and never substitute a fake interpreter.
The whitelist suite independently resolves `python` and PowerShell from the
parent's PATH, supplies the child environment explicitly, and also exercises
Windows PowerShell when installed. A skipped runtime is an open compatibility
gate, never a whitelist pass.
