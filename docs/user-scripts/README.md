# User-script protocol (draft for 1.3.0)

This protocol is implemented but is not selected by a production route yet.
[ADR 0086](../adr/0086-user-scripts-in-saved-rules.md) is Proposed. Integration must
pass the applicable gates before enabling scripts.

Scripts belong only to user Saved Rules. Built-in profiles, IC file presets and
built-in rules cannot reference them. **Global scripts are experimental and scoped
only to the Customized Merge (`general-merge`) page for user Saved Rules** (owner decision,
2026-12-04). Standard, AB and CtrlRAM do not receive globals. This release requires
synthetic execution evidence only, with no firmware acceptance claim. The dormant
adapter accepts caller-supplied globals; it is not a production workflow selector.
CLI `run <rule-file>` is later work, with no assigned version. It is not cancelled
and is outside 1.3.0. See ADR 0086's [implementation gaps](../adr/0086-user-scripts-in-saved-rules.md#remaining-implementation-gaps).
The dormant RuleRun adapter now connects the existing Application sequence,
mapping executor and Infrastructure stores. It implements ordering, exact-hash
approval, skips, CLI consent parsing and optional report audit. Production route
selection and settings/import UI remain integration work.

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

The host must refuse writes outside the writable union and any global image
length change. Refusal is `Unusable/OutputMutationNotAllowed`: no bytes are adopted
or published, and no later global runs. On this base, pre/post resize tails still
escape refusal at `src/NvtFwCombiner.Application/UserScripts/UserScriptOutcome.cs:187-194`.
This gap does not permit outside-range writes. The report gives old/new lengths and exact uncovered
changed ranges, including refused mutations. A removed tail uses original work
addresses; an appended tail uses resulting work addresses. Missing work.bin is
unusable. Input-copy changes are never adopted.

The script timeout defaults to 60 seconds and accepts 1 through 600 seconds.
The same bound applies separately to interpreter probing. The shared runner
handles cancellation, bounded captured output and process-tree termination.
ADR 0081 describes cleanup observations: they do not prove that every detached
descendant has stopped.

## Identity, approval and audit

Import stores script source in user data. Rules reference imported name plus
SHA-256. Before any process starts, the host verifies source bytes and queries
the approval-store port for that exact hash. A new hash returns `ApprovalRequired`;
it never silently approves or executes. Content changes require approval again.
Persistent approval storage is implemented behind that port. The dormant CLI
accepts repeatable `--allow-script <sha256>`: exactly 64 hex characters, with
case-insensitive input normalized to lowercase. Prefixes, whitespace and other
forms are refused. Each CLI grant lasts for this run only and is not persisted.
Existing stored approvals still apply. Missing confirmations include each
name/hash and the exact `--allow-script` argument to add. `--yes` does not
approve scripts.
Page confirmation remains integration work. Production CLI dispatch is deferred
beyond 1.3.0 without an assigned version.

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

The same user folder holds strict schema-version-1 `script-approvals.json`:
`{"schemaVersion":1,"approvedSha256":[]}`. Each entry is an exact lowercase
SHA-256. The file is bounded to 1 MiB; corrupt, unknown, duplicate or mistyped
fields never grant approval. Atomic writes and a persistent exclusive lock
preserve other processes' approvals. Revocation removes only the selected hash.

For an eligible user rule, the sequence runs ordered **pre scripts → mapping steps → post
scripts → global scripts**. Each script receives the actual preceding work bytes.
RuleRun supplies independent original input slots. Every pre step explicitly
names its slot; its result replaces only that slot for mapping and later pre
steps on the same slot. The existing compiler rebinds changed lengths before
mapping; the existing engine executes once. `inputs/` continues to describe
original snapshots. The compatibility single-image sequence callback remains
available for existing callers. The complete applicable source/approval list is checked
before the first process starts; the result lists all missing hashes together.

Experimental Customized Merge globals are configured by the caller in their declared order. A rule's
skip set contains exact imported name/hash identities. Skipped globals are not
read or executed but remain in the audit as `SkippedByRule`. Changing a global's
hash makes it a new identity, requiring approval and a new explicit skip if
desired. Global invocations use `step.phase: "global"` in request.json.
For every built-in rule, including Standard, AB and Replace, globals are recorded
as `NotApplicable` and start no process. Built-in local scripts are refused.

Failure or cancellation returns no final output, retaining the audit of completed
scripts and the failing/cancelled step. Non-refusing warnings permit continuation;
mutation warnings retained on a refused outcome never grant usable bytes.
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
scripts. Library/approval failures retain the exact imported name in `subject`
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
carriers without access are excluded. Host-observed script writes pass through
the same classifier admission and restricted-region/integrity policy as mapping
writes, using their named input or output address space. Cancellation or a
newer run stops subsequent processes and publication. The staged host retains
cleanup ownership for each invocation.

**NFC cannot stop scripts from accessing the network or other files, starting
processes or writing outside staging.** Staging, hashes and approval are not an
operating-system sandbox. Approve only source you trust.

## Helpers and examples

The staged `nfc_script` Python module provides `region(name)` (bounded memoryview,
read-only when declared), `field(name)` (decoded value or None),
`input_bytes(slot)` (immutable `bytes` from the exact `inputs[].slot` copy),
`output("flashcode")` (the full post/global work memoryview),
`warn(message, region=None)` and `save()` (work.bin and result.json). Unknown names
raise `KeyError`; `output` also refuses pre steps, whose work image is an input.
`flashcode` is a helper alias, not a new region, address space or write grant.
Scripts can bypass these conveniences; the host still audits work.bin against the
unchanged caller-declared writable union. There is no PowerShell helper to extend;
PowerShell scripts read the existing protocol directly.

### Names available to Customized Merge

The current `logical-output` IC layouts declare `regions: []`, `fields: []` and
the input slot `source`; `rules/general-merge.yaml` declares that input and the
`output-image` mapping root. Thus no TP, DP or LDC name exists in this generic
layout. Those names must come from an explicit layout or Saved Rule input ID;
they are never inferred from a filename, hash or marker. The dormant adapter
projects only `map` regions in the active space (clipped to work length), and
layout field IDs with dotted child IDs. Unsupported locations/decoders give null
field locations/values. Each bound Saved Rule input ID becomes `inputs[].slot`.
The full output is internally `output-image`, staged as `work.bin` in the protocol
address space `work`; `output("flashcode")` names those same output bytes.

[Customized Merge example](customized-merge.py) reads the synthetic `source`
input `[0x11, 0x22, 0x33]`, accesses the same 32-byte output through `flashcode`
and an explicitly declared `flash` map region, then reverses the three bytes
inside writable `work:[0, 3)`. The synthetic base plan is `general-merge`, with
zero blank fill and a fill operation declaring that write allowance. RuleRun
tests import this file with hash approval and execute it using the real Python
interpreter, library, staged host, mapping engine and atomic output publisher.
They compare all 32 output bytes and the original input, and require no output
on unknown input/region names or a narrowed writable allowance. No production
route, CLI entry or screen is enabled.

### Scope split proposal (not implemented)

Reuse pre steps for selected input slots; keep post/global steps on the output.
A flashcode scope can select the existing full work image. TP/DP scopes can
select explicitly declared input IDs for pre steps or map regions for output
steps. Reuse the existing request projection and compiled write allowances,
intersected with the selected declared region; do not add an execution system.
LDC has no fixed window: its position must be resolved from the LDC file through
the existing declaration/compiler owners before an output region can be scoped.
Unavailable location means refusal, not a guessed fixed range. Scope selection
remains a proposal. CLI `run <rule-file>` is deferred, with no assigned version.

[Python example](example.py) and [PowerShell example](example.ps1) modify one
synthetic byte in a writable `demo` region. The Python example reads
`demo.version`. These are examples, not built-in firmware rules.

After loading the fixed NFC test-area environment, run:

```text
python -B -m unittest discover -s tests/scripts -p test_user_script_examples.py -v
python -B -m unittest discover -s tests/scripts -p test_user_script_environment.py -v
```

The Python example uses the test process's interpreter. PowerShell uses pwsh or
Windows PowerShell when available; its test explicitly skips locally when neither
exists and fails on CI if PowerShell is missing.
Host integration must run both original examples with installed runtimes before
enabling the feature. Most C# script tests use a fake runner; the Customized Merge
example tests require installed Python (`python.exe` on Windows, `python3` elsewhere)
and fail when it is missing, rather than treating a skip as execution evidence.
The whitelist suite independently resolves `python` and PowerShell from the
parent's PATH, supplies the child environment explicitly, and also exercises
Windows PowerShell when installed. A skipped runtime is an open compatibility
gate, never a whitelist pass.
