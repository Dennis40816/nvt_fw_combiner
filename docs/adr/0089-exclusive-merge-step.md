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
write that byte. With two or more, fail even if their values are equal.

Scan all slots and addresses before writing any target byte. Return one typed
failure with the target space and maximal half-open conflict ranges sorted by
address. Each range carries the contributing slot ids in declaration order.
Merge adjacent ranges only when their contributor sets are equal. Retain the
first 256 ranges and the complete maximal-range count. These facts support hex
viewer navigation without parsing text. Cancellation before commit writes nothing.

The step follows the existing overlap validation against other operations.
Nothing weakens Reject, AllowDeclared or same-sequence dependency checks.
CRC, relocation and external tools remain later operations, never slots.

Every executable slot fact participates in the canonical plan fingerprint.
Existing operation fingerprints retain their bytes. Application carries the
same typed failure with a stable message code and arguments. CLI and UI rendering
are later work. Consumers must handle the kind explicitly or refuse it.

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
