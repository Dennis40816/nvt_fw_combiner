# ADR 0089: Exclusive merge step

- Status: Accepted
- Date: 2026-11-30
- Owner decision: 2026-11-30 16:27
- Scope: Domain plan and engine contract; NT51951 is the only planned adopter in 1.3.0
- Builds on: ADR 0031, ADR 0043, ADR 0087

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

A whole-file compare violates source-window authority. Comparing before placement
creates false TPB conflicts. Last-write-wins accepts ambiguous content. A script
or another executor duplicates semantics. These alternatives are rejected.
