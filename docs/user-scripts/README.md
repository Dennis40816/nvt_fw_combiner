# User-script protocol (draft for 1.3.0)

This protocol is selected by Customized Merge Build in the GUI and CLI.
[ADR 0086](../adr/0086-user-scripts-in-saved-rules.md) is Proposed. Integration must
accept any further policy changes before enabling additional script routes.
The owner-authorized Customized Merge Build slice collects consent for each Build
in the existing Build Settings dialog. N-44 (owner decision 2026-12-16) allows
global scripts to change the output length: when final and mapping lengths differ,
the same modal warns with both lengths and requires confirmation before publication.
Cancel or missing confirmation publishes nothing and leaves no output file or bundle.
Equal lengths add no step. Confirmation is per Build and never stored; scripts do
not rerun when publication is confirmed. In **Build settings**, expand **Detail**
beside the script count. Clear the checkbox for each global script you want to
skip for this build.

For CLI `customized-merge build`, `--allow-global-scripts` grants consent for the
configured globals for this invocation only. Scripts are not sandboxed: use it
only after reviewing the exact names and SHA-256 values listed by a refused run.
If any global script is selected and you omit the flag, the command exits
non-zero before running scripts or publishing.
If scripts change the length, the command reports the mapping and final lengths
and publishes nothing unless `--allow-script-length-change` is also present.
Both flags together permit resized output; neither flag is saved. With no global
scripts, bytes and messages are unchanged. Preview does not run scripts.

`--skip-global-script <name>=<sha256>` (repeatable) skips one configured global for
this invocation only. `customized-merge build` and `run <rule.json>` both take it.
Use the exact imported name and the full SHA-256 that a refused run lists. A skipped
global is not read or run and needs no `--allow-global-scripts` consent. If every
configured global is skipped, the build needs no consent flag. A name or hash that
matches no configured global is a usage error (exit 64), so a script whose hash
changed is never run by `--allow-global-scripts` behind a stale skip. The option is
not saved. Saved `customized-merge` settings are unchanged.

A Saved Rule can store skips. Save it in the app after a Build with the script
unchecked. [Saved Rule 3.0](../contracts/saved-composition-rule-v3.md#skipped-global-scripts)
describes what happens when the script has changed or is missing.

`CompositionRunService` runs ordered globals for Customized Merge when
script preparation and execution are configured. Built-in profiles and IC
file presets cannot select user scripts. Desktop and `run` refuse Saved Rules
that list their own scripts. Customized Merge uses only the `global` phase of
the protocol below.

## Staging and invocation

`UserScriptRunner` acquires private staging for each invocation and releases
it after cleanup. Consecutive globals can use the same Composition run ID
once the preceding invocation has released its directory.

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
  "outputLength": 4
}
```

`step.number` starts at zero. `phase` is `pre`, `post` or `global`. Parameters
are a rule-supplied object. Regions and fields are caller-declared IC facts.
Region access is `write`, `read-only` or `hidden`; hidden is a helper visibility
rule, not a confidentiality boundary. Field values are decoded JSON values;
null means unavailable. An unavailable or unsupported field location is also
null; it is never guessed from a marker, filename or hash. Input length and lowercase SHA-256 describe the original
copy. `outputLength` is the initial work.bin length.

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
returned for reuse, later scripts do not run, and Composition publishes no output.
The refused audit retains both lengths, hashes, exact changed/outside ranges,
warnings and notes (owner decision of 2026-12-04).

Longer, shorter and empty work.bin results retain the host's warning behavior.
For the active global-script Build route, N-44 requires confirmation with both
mapping and final lengths before publishing any changed-length result.
Appended or removed tails alone do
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
identical bytes. `UserScriptRunPreparation` returns all missing names and
hashes together. The caller retries with the confirmed hashes and matching
catalog revision. See the [preparation contract](../contracts/ui-ports-v1.md).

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

Customized Merge applies the mappings first. It then runs the selected global
scripts in the order shown in Settings. The first script receives the mapped bytes.
Each later script receives the previous script's output.
The sequence checks every applicable source and grant before starting a script.
The Composition integration supplies a mapping callback and ordered globals.

Each skip matches the exact imported name and SHA-256. Saving a skip in a
Saved Rule never grants consent. NFC does not read or run skipped globals.
The sequence audit lists them as `SkippedByRule`. Changing a global's
hash makes it a new identity, requiring approval and a new explicit skip if
desired. Global invocations use `step.phase: "global"` in request.json.
For every built-in rule, including Standard, AB and Replace, globals are recorded
as `NotApplicable` and start no process. Built-in local scripts are refused.

Failure or cancellation returns no final output, retaining the audit of completed
scripts and the failing/cancelled step. Warnings permit the sequence to continue.
The per-script immutable audit preserves interpreter/version, parameters,
exit/duration, complete host mutation facts, length change, before/after work
hashes, ignored input-copy changes, warnings and global skip/applicability.
`UserScriptRunAudit` retains the ordered steps and `ProcessedByUserScript`
for catalog callers. The Composition report carries preparation, sequence
status, typed store failures and ordered audit entries when scripts were
requested. Runs without script intent omit the script block.

The retired IC YAML format no longer supplies script steps or phase defaults.
For Customized Merge, Composition grants
write ranges from compiled operations on the logical output. Final validation
uses the actual bytes returned by the sequence before publication.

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

[`customized-merge.py`](customized-merge.py) and
[`customized-merge.ps1`](customized-merge.ps1) do the same work. Each reads the
original input of the first mapping row by its binding name
`customized-merge-map-1`, reads the already built image (`work` in Python,
`work.bin` in PowerShell), and XORs two bytes in the declared writable `work`
range `[2, 4)`. Their indexed writes keep the image length. Both run unchanged
on the Customized Merge page. The number in the name is the row's place in the list:
the first row is `customized-merge-map-1`, the second is `customized-merge-map-2`.
A loaded Saved Rule numbers its rows from 1. When you remove a row, the rows below it
move up and take the lower numbers. So the names always run from 1 to the number of
rows. The Operations tab of the Report page titles each mapping with its binding name,
for example `2. customized-merge-map-2`. To read another row, change the name in your
copy to the name of that row's place.
Import one file through the
existing script library, select it as a global script and confirm its exact hash
for that run in Customized Merge Build Settings. Set the first row's target start
to `2` with length at least `2` so `[2, 4)` is writable, and select an input with
at least two bytes. The output length must be at least `4`. The PowerShell example
reads `request.json` itself: it finds the input with an exact, case-sensitive
`inputs[].slot` comparison and joins that entry's staged `path` to the working
folder. The helper process tests check named artifact access in both languages;
`CustomizedMergeScriptRunTests` separately covers the production page, consent and
publication with synthetic data. Preview does not run globals.

Names are exact and case-sensitive:

- **Original input:** `input_bytes("customized-merge-map-1")` looks up `inputs[].slot` and reads
  that entry's staged `path`. For a Customized Merge mapping, use its existing
  retained execution plan's input binding ID, which is the row's `MappingId` (for example,
  `customized-merge-map-1`). The accepted-session script request uses the existing
  retained General execution plan; it does not expose the report binding's address-space ID. The planner's separate source address-space name is
  `<MappingId>-input` (for example, `customized-merge-map-1-input`); it is **not** the binding
  name. Neither the selected filename nor a guessed firmware type is a binding.
  See [General Merge mapping construction](../../src/NvtFwCombiner.Infrastructure/Composition/BuiltInGeneralAuthoringPlanner.GeneralMerge.Mapping.cs).
  The route must supply accepted original snapshots with those binding names as
  protocol slots. The helper reads the staged originals, not modified pre-step
  bytes or the selected file's host path.
- **Built output:** `output("work")` exposes the current `work.bin` buffer used
  by the existing protocol. `work` is its only output keyword; the host currently
  transmits no product-name dictionary or `flashcode` alias. The helper does not
  invent one from regions, filenames or IC facts. The returned view reads and
  edits the same buffer that `region()` and `save()` use. It cannot resize that
  buffer, but it does not constrain writes to `writable`; the host independently
  refuses changed bytes outside the declared union. Raw file writes still have
  the same host audit and per-Build length-change confirmation policy.

An unknown input raises `KeyError: 'Unknown input binding: <name>'`; an unknown
output raises `KeyError: 'Unknown output keyword: <name>; expected work'`.
The example stops without saving when a lookup fails. A non-zero process exit
makes the host result unusable.

For the synthetic fixture, the original `customized-merge-map-1` input is `10 20 30 40`, the built image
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
Host integration must run both examples with installed runtimes before enabling
the feature. C# unit tests use a fake runner and need neither runtime installed.
The whitelist suite independently resolves `python` and PowerShell from the
parent's PATH, supplies the child environment explicitly, and also exercises
Windows PowerShell when installed. A skipped runtime is an open compatibility
gate, never a whitelist pass.
