# User-script protocol (draft for 1.3.0)

This protocol is implemented but is not selected by a production route yet.
[ADR 0086](../adr/0086-user-scripts-in-saved-rules.md) is Proposed. Integration must
accept its policy changes before enabling scripts.

Scripts belong only to user Saved Rules. Built-in profiles, IC file presets and
built-in rules cannot reference them. Global scripts run after user rules only.
The dormant Application sequence and Infrastructure stores implement ordering,
exact-hash approval and skips. Production rule selection, settings/import UI,
CLI approval parsing and report text remain integration work.

## Staging and invocation

The host creates a new private staging folder for each invocation:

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
null means unavailable. Input length and lowercase SHA-256 describe the original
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

A successful script's actual work.bin is usable even when its length changes
or it writes outside the writable union. Both produce warnings. The report gives
old/new lengths and exact uncovered changed ranges. A removed tail uses original
work addresses; an appended tail uses resulting work addresses. Empty work.bin
is a length change; missing work.bin is unusable. Input-copy changes are never
adopted.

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
Persistent approval storage is implemented behind that port. GUI confirmation
and CLI `--allow-script <sha256>` parsing will be integrated separately.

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

For a user rule, the sequence runs ordered **pre scripts → mapping steps → post
scripts → global scripts**. Each script receives the actual preceding work bytes.
The caller supplies the initial pre work image and adapts the existing mapping
stage to its final bytes. The complete applicable source/approval list is checked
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
Report wording is a later lane; stable typed codes are available now.

**NFC cannot stop scripts from accessing the network or other files, starting
processes or writing outside staging.** Staging, hashes and approval are not an
operating-system sandbox. Approve only source you trust.

## Helpers and examples

The staged `nfc_script` Python module provides `region(name)` (bounded memoryview,
read-only when declared), `field(name)` (decoded value or None),
`warn(message, region=None)` and `save()` (work.bin and result.json). Scripts can
bypass these conveniences; the host still audits work.bin.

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
Host integration must run both examples with installed runtimes before enabling
the feature. C# unit tests use a fake runner and need neither runtime installed.
The whitelist suite independently resolves `python` and PowerShell from the
parent's PATH, supplies the child environment explicitly, and also exercises
Windows PowerShell when installed. A skipped runtime is an open compatibility
gate, never a whitelist pass.
