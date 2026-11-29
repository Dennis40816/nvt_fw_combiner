# ADR 0086: User scripts in Saved Rules through the staged host

- Status: Proposed
- Date: 2026-11-30
- Scope: 1.3.0 protocol preparation; no production route activation
- Related: ADR 0002, ADR 0081, staged external processor host (#709)

## Context and owner authority

On 2026-11-27 at 07:20 the owner accepted the recommendation to allow scripts in
user Saved Rules: "按照建議" ("Follow the recommendation"). The same decision
changes user-rule blocks into warnings except where no output can be produced:
"擋都改成警告" ("Change blocks to warnings"). At 08:43 the owner chose
"B：只套自訂規則" ("B: apply only to custom rules") for global scripts.

This lane prepares the protocol only. Existing AGENTS.md, SPEC.md and built-in
processing policy remain unchanged. They must be amended under their own gates
before any production selector enables this path.

## Proposed decision

Application owns the typed user-script request, approval-store port and terminal
outcome policy. Infrastructure extends `StagedExternalProcessorHost` with the
`user-script` protocol. It reuses the existing runner's lifecycle, cancellation,
timeout, bounded streams and cleanup facts, `ExternalStagingDirectory`, `ByteDiff`
and checked range subtraction. No adapter creates a second process runner,
firmware executor, mutation auditor or output publisher.

Scripts operate on work.bin and inspect original input copies. The host verifies
name plus SHA-256, requires explicit approval of a new hash, stages verified
source, resolves only Python or PowerShell from settings/platform defaults and
launches argument lists. Inputs are never adopted from changed staged copies.

Exit failure, timeout, missing interpreter, incomplete cleanup or unreadable
output/result makes output unusable. Length changes and exact writes outside
declared work ranges remain usable with warnings for user scripts only.
Built-in processors retain fail-closed write authority.

`result.json` is optional, bounded to 64 KiB, strictly typed and rejects symbolic
links/reparse points, unknown and duplicate fields. Script warning annotations
cannot create host changed-range evidence. The [protocol](../user-scripts/README.md)
defines fields, examples, limits and audit behavior.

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
> writes outside declared ranges. For user Saved Rule scripts only, exact
> outside-range writes and length changes produce warnings and the actual
> work.bin bytes are adopted when all usability checks pass. Input-copy changes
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

Rejecting all outside-range changes would contradict the accepted warning
decision. Launching scripts from a second host would duplicate process and audit
ownership. Allowing scripts in trusted IC data would cross the declared trust
boundary. All are rejected.

This protocol adds no support claims, firmware algorithms, profile facts, output
naming rules or UI behavior. Existing CRC/Legacy routes are unaffected. Future
rule integration must supply canonical facts and use this host, implement import
and persistent approval, present warnings/audit evidence, and respect global
ordering/skip settings without adding another execution model.

## Verification and activation gates

- Fake-process tests cover timeout, exit failure, cleanup failure, missing
  interpreter, exact outside ranges, length changes, bounded/typed JSON, input
  mutations and hash approval. No installed interpreter is needed for unit tests.
- Architecture tests reject script references in built-in definitions and include
  negative controls proving the detector catches violations.
- Python helper and both executable examples need real-runtime smoke execution.
- Required review: independent R2 architecture/contract review, affected tests,
  scoped Polytail and the host's build/analyzer checks. This Proposed ADR and
  unexecuted tests do not certify integration or release readiness.
