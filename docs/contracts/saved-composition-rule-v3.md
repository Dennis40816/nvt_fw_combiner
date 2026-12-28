# Saved Rule 3.0 for Customized Merge

```json
{
  "schemaVersion": "3.0",
  "name": "NT51929 TP + DP",
  "ic": "NT51929",
  "mode": "customized-merge",
  "output": { "size": "0x40000", "fill": "0xFF" },
  "copies": [
    { "from": "tp", "at": "0x00000", "to": "0x00000", "length": "0x20000" },
    { "from": "dp", "at": "0x00000", "to": "0x20000", "length": "0x20000" }
  ],
  "scripts": []
}
```

All fields shown are required. Use a nonblank display name and the exact IC ID.
Each use checks the current built-in catalog for `customized-merge`, the only
mode. The file contains no IC data hash, parent binding, profile ID or paths.

The output starts with `size` bytes of `fill` (0x00 through 0xFF). There is no
default. Each ordered copy reads `length` bytes at offset `at` in the BIN
bound to `from` and writes them at offset `to` in the output. At least one
copy is required. Slots can repeat. Names start with an ASCII letter or
digit and contain only ASCII letters, digits, dots, underscores and hyphens.
Comparison is ordinal and case-sensitive.

Each script entry contains only `name` (a plain imported script filename) and `sha256`
(64 lowercase hex digits). NFC validates and preserves the ordered entries.
It does not run them or store consent, interpreters or script bodies.

## Skipped global scripts

One optional field may follow `scripts`. It names the configured global scripts
this rule leaves unchecked in Build settings:

```json
  "skippedGlobalScripts": [
    { "name": "tail_mark.py", "sha256": "0000000000000000000000000000000000000000000000000000000000000000" }
  ]
```

Entries have the same two fields as `scripts`. The array may be empty. The same
name and hash twice refuses the file. Writers omit the field when nothing is
skipped, so such a file is the same as before. NFC 1.3.0 refuses a file that has
it and therefore never runs a script the file asks it to leave out.

A skip matches the exact name and hash. It grants no consent: every Build still
asks for consent to the scripts it runs.

- Open rule: a matching script starts unchecked in each Build settings list.
- Save stores the choice of the last Build. With no Build since the rule was
  opened, it keeps the stored entries.
- A Build replaces the entries of every script name it lists. Entries for names
  this computer does not configure are kept.
- When the same name has different content, Build settings opens the script
  details and names the changed script. Choose whether to run or skip that
  version before continuing. Ordinary consent alone cannot run it.
  CLI `run` refuses it even with `--allow-global-scripts` until the rule is
  saved again. If that script also lacks an interpreter, the CLI reports
  the changed content first. A name that is not configured is ignored.
- A choice that is not saved yet is dropped when the IC changes or every source
  is removed.
- Both entry points apply saved skips before checking interpreters. A skipped
  script stays available in Build settings. Selecting it requires its interpreter.

## Reading and writing

Use UTF-8 JSON. Reject duplicate or unknown properties, comments and trailing
commas. Byte values are strings with a literal `0x` and one or more hex digits
in either case. Leading zeros are allowed. Size and length must be positive.
Customized Merge checks range arithmetic, output bounds, target overlap and
resource limits using the minimum input length required by each copy.

At run time each distinct slot needs a BIN binding. The caller resolves
file paths before binding them to the draft. The existing Customized
Merge session must inspect actual files, check their lengths and source
ranges, and apply current IC and planner checks. Inspection alone reads no BIN.

Writers enforce the same checks and use the property order shown above,
two-space indentation, LF, one final newline and UTF-8 without a BOM. Keep
non-ASCII names unescaped. Write uppercase hex digits after `0x`, two for
fill and at least five for every other byte value.

## CLI build

```text
nvt_fw_combiner run nt51929-tp-dp.json --slot tp=TP.bin --slot dp=DP.bin --output out.bin
```

Bind each distinct slot exactly once with `--slot name=path`. The first
`=` separates the name from the path. Relative paths start in the current
working directory. The rule supplies the IC, size, fill and ordered copies.
`run` builds immediately and has no preview. It refuses 2.0 files and
lists any scripts in a 3.0 rule before refusing to read the BINs.

The build uses the same default filename, checks and delivery options as
`customized-merge build`. Choose `--output <path>` or `--bundle-parent
<existing-directory>` with optional `--bundle-name <plain-folder-name>`.
Either form accepts `--report <path>`. Output and report paths must preserve
the rule file and all bound BINs. When the app saves a report to a local path
in the session that built it, it protects those files and every file delivered
by that run. After a restart, Report History retains only the primary output
path for this check.

## Compatibility

[Saved Rule 2.0](saved-composition-rule-v2.md) is retired. NFC refuses it with
`saved-rule.v2.unsupported` and does not convert it. Other versions are refused.
Higher versions and unknown properties prompt users to check for a newer NFC.
Later versions may add optional properties and will never change the meaning
of an existing property.
