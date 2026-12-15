# ADR 0089: Exclusive merge step

- Status: Partially superseded by [ADR 0090](0090-nt51951-separate-ldc-slot.md), 2026-12-15
- Date: 2026-11-30
- Owner decision: 2026-11-30 16:27
- Scope: Domain plan and engine contract; NT51950 and NT51951 Standard Merge adoption in 1.3.0
- Builds on: ADR 0031, ADR 0043, ADR 0087

## Standard Merge amendment, 2026-12-15

The owner cancelled broad exclusive adoption for Standard Merge on 2026-12-15 at 16:02.
The Domain and engine `ExclusiveMerge` operation, `IcStepKind.Overlay`, YAML `overlay` kind and their mechanism tests remain available.
NT51951 256k with LDC is the sole route that retains the exclusive step by default, including when LDC is omitted, until the owner decides how to paste 256k LDC. Its whole-file LDC capture contains `0xFF` outside the LDC windows; replacing it would erase DP bytes.
The other NT51950/NT51951 Standard Merge routes use an absolute DP copy, then replace TP and selected primary LDC windows without conflict errors or warnings; [ADR 0090](0090-nt51951-separate-ldc-slot.md) retains the ranges.
Here absolute means `CopyRange` with `reject`, replace means `ReplaceRange` or `replace-existing`, and exclusive means `ExclusiveMerge`. Published operation and region ids, and YAML `kind: overlay`, remain unchanged. The remaining sections record the earlier decisions and implementation history.

## Context

Range overlap alone cannot decide whether placed firmware slots contribute
content at the same address. Whole-file comparison reads bytes outside the
declared source windows. TPB must be placed at its bank address before comparison.

## Decision

The existing planner and CompositionEngine gain one ExclusiveMerge operation.
There is no second executor or script merge path.

The step declares one target address space and an ordered list of slots. Each
slot declares its unique id, source address space, half-open source window and
equal-length destination range in the target space. Only the declared window is
read. Destination ranges may overlap. The union of those ranges is the step's
write authority; its outer envelope does not grant writes in gaps.

At each placed address, 0xFF means empty. With no non-empty contributor, retain
the target byte, including the route's declared initialization fill. With one,
write that byte. With two or more equal values, write the value and record a
warning. With two or more different values, fail without writing any target byte.

Scan all slots and addresses before writing any target byte. Different values
return one typed failure with the target space and maximal half-open conflict
ranges sorted by address; otherwise equal overlaps produce one typed warning. Each range carries the contributing slot ids in declaration order.
Merge adjacent ranges only when their contributor sets and conflict kinds are
equal. Retain the first 256 ranges and the complete maximal-range count. These facts support hex
viewer navigation without parsing text. Cancellation before commit writes nothing.

The step follows the existing overlap validation against other operations.
Nothing weakens Reject, AllowDeclared or same-sequence dependency checks.
CRC, relocation and external tools remain later operations, never slots.

Every executable slot fact participates in the canonical plan fingerprint.
Existing operation fingerprints retain their bytes. Application carries the
same typed diagnostic with a stable message code and arguments. CLI and UI reuse
their existing issue rendering. Consumers must handle the kind explicitly or refuse it.

## Amendment: equal-value conflicts, 2026-12-01

Owner decision (2026-12-01 13:50, English translation): “Two or more equal non-0xFF writers still
conflict, but the conflict is a warning and the build produces the BIN.” Only
0xFF is empty; 0x00 remains data. Different-valued conflicts remain errors and
the entire step commits nothing, including earlier equal-valued or single-writer
addresses. A failed step reports only its different-valued ranges.

Both kinds reuse `ExclusiveMergeOverlapDiagnostic`, the existing range collector
and the `CompositionIssue` severity/issue-list path. Each kind retains the first
256 maximal half-open ranges in address order and its complete range count;
adjacent ranges require the same kind and ordered contributor set. Warnings use
`execution.exclusive-merge.equal-values`; errors retain
`execution.exclusive-merge.overlap`. Stable arguments name the target space,
reported/total counts, addresses and source slots. Application preserves the
original issue in the run result, operation summary and report JSON. CLI prints
its address/slot message; desktop adds English and Traditional Chinese help
through its existing message-code resources and original diagnostic display.

No profile, IC file or route adopts this step in this amendment. Existing route
outputs and all plan fingerprints remain unchanged. Compilation, analyzers,
behavioral tests and independent review are host gates, not claimed by local edits.

## Adoption and evidence

### Standard Merge amendment, 2026-12-05

The owner authorized NT51950 and NT51951 Standard Merge to use one shared
`ExclusiveMerge` for all selected inputs. Each source participates at its own
addresses; an omitted participation range means the complete captured file.
Initialize output-image `[0, M)` to `0xFF`, where `M` is the maximum captured
whole-file length of all selected inputs, before input normalization. Apply the
existing empty, equal-value warning and atomic different-value refusal rules
to every participating source together. No TP, IC or LDC-specific merge branch
is permitted. The union of participation ranges remains the write authority.

The coordinator interprets TP participation as flash `[0xA000, 0x37000)`;
the owner did not state this range word for word. DP participates as a complete
file. Existing input checks and nonstandard-length warnings stay. The
2026-12-10 amendment of [ADR 0090](0090-nt51951-separate-ldc-slot.md) removes
the selected LDC from this exclusive step for 512k and 1024k: it is pasted afterwards
in primary windows only, with no uniform-content warning. The 256k route keeps
the selected LDC in this exclusive step as a complete file, with its minimum length
and uniform-content warning, unchanged from 1.2.1.

This amendment supersedes the NT51951-only adoption restriction below and the
DP-bound output-length rule for these Standard routes. AB Merge is excluded.
It introduces no CRC or integrity operation and opens no closed public gate.
Unknown integrity remains unknown. Both `51950-dp-256k` and `51951-dp-512k`
require complete candidate-versus-existing-expected output comparisons. Changed
bytes or newly refused selections, beyond the authorized different-value
refusal, are findings requiring disposition, not parity claims. Other capacities,
selected LDC and synthetic cases require independent complete-output oracles;
those checks do not confer Golden certification.

The coordinator's follow-up interpretation on 2026-12-05 extends the existing
binding-scoped DP/TP preservation proof to all six Standard routes without LDC.
Output extension retains the input header/CRC content as the old implementation
did; it creates no verification or recomputation duty and claims no verified
CRC. The proof follows the initializer and immutable input contracts, including
fixed layouts without a source envelope. Raw layouts remain `unknown`. Selected
optional content does not inherit the DP/TP proof; it needs its own
preservation proof ([ADR 0090](0090-nt51951-separate-ldc-slot.md#integrity-and-evidence)).
Metadata admission and the
complete template plan pin remain mandatory. Firmware-owner acceptance on the
pull request remains required. The existing DP source-view coverage refusal is
independent of output growth and remains in force.

The following paragraphs record the original adoption boundary, superseded
only for the two Standard Merge members by this amendment.

This change wires no profile, IC file or route. Existing routes, fills and outputs
remain unchanged. NT51951 alone may adopt the step in 1.3.0 after its separate
input, range, integrity and complete Golden gates pass. This ADR supplies no LDC,
CRC, relocation, capacity or version facts.

The long-term goal is to move all routes one by one. Each migration must preserve
complete output equality with its owner-certified Golden, including route fill.
A migration without that evidence cannot claim parity or support.

## Verification

Synthetic tests cover windows, placement, all contributor counts, equal values,
maximal ranges, the diagnostic cap, cancellation and atomic failure, fill
preservation, declared writes, provenance and fingerprints. A naive byte oracle
checks generated cases. The host runs compilation, analyzers, affected tests and
review; firmware adoption also requires independent Golden and write-range evidence.

## Alternatives

Comparing outside a declared participation window violates source-window authority. Comparing before placement
creates false TPB conflicts. Last-write-wins accepts ambiguous content. A script
or another executor duplicates semantics. These alternatives are rejected.
