# NT51950/NT51951 DP Length Policy

Source: `IC_FlashMap.xlsx`, sheet `51950 DP Perspective`; owner decision recorded
in the [1.1.10 delivery checklist](../ui/v1.1.10-delivery.md#dp-大小與-warning-設計)
on 2026-09-23. This document describes Standard Merge. AB Normal has its own
bank operations and needs separate admission and output evidence.

## Standard overlay amendment, 2026-12-05

The owner authorized one `ExclusiveMerge` over all selected inputs at their
own addresses. Initialize output-image `[0, M)` to `0xFF`, with `M` the maximum
captured whole-file length of all selected inputs, before normalization. DP
and selected optional LDC participate as complete files. TP participates in
flash `[0xA000, 0x37000)` as the coordinator's interpretation; the owner did not
state that range word for word. FF contributes no value, equal non-FF values
warn, and different values fail atomically without output. No new CRC or
integrity step is introduced; AB Merge remains outside this change.

The 2026-12-09 decision below supersedes the three-capacity restriction and
nonstandard-DP template selection described here; other input checks, naming
and DP length warnings remain. The source envelope must distinguish
captured DP length from actual output length: a longer TP or LDC does not make
the DP longer. Necessary source reads must fit their own sources; output writes
must fit `M`. The old DP-only `0x37000` output-target minimum does not apply
when another selected input supplies the required output extent.

On 2026-12-09 the owner removed the NT51951 Standard Merge LDC minimum length,
container-size warning and fixed-window uniform-content warning, retaining
empty-input refusal and whole-file participation. At 12:30 the owner also
removed fixed Standard Merge input capacities for NT51950 and NT51951: output
length is the longest selected input across all slots, with NT51950 retaining
its current merge mechanism. AB Merge remains unchanged. Both existing Golden cases require
complete comparisons with unchanged expected bytes. Other capacities,
nonstandard lengths, long TP, selected LDC and N-input tests use independent
complete-output oracles and confer no Golden certification. Closed public
gates stay closed.

Each IC retains one metadata template and one Standard Merge route: NT51950
`nt51950-standard-merge-256k`, NT51951 `nt51951-standard-merge-512k`. Template
capacity is not an execution limit. Public authoring and length-only requests
select that route and carry the requested or captured DP extent to the shared
compiler. DP source views use the captured extent; output writes use `M`.
The three expected sizes remain only the nonblocking
`DP_NONSTANDARD_SIZE_WARNING`. TP retains its own source coverage, marker and
IC Count checks. General Merge keeps its separate `0x100000` default.

Execution disclosure retains `DirectGolden` only at the existing Golden DP and
output lengths (NT51950 `0x40000`, NT51951 `0x80000`) and the existing route
evidence conditions. Other lengths use `SyntheticOracle` or the route's lower
existing evidence. Selected NT51951 LDC remains `ContractOnly`. Metadata
admission and the complete template plan pin remain mandatory. Frozen V2
metadata envelopes retain their provenance; the active shared metadata family
projects the retained templates, the declared AB bank companion and their referenced
regions and relationships. NT51950 cascade AB retains the `0x80000` companion
map/read-view solely for bank memory context; it has no Standard Merge route or
full-image discovery offering. Bank plausibility uses its declared bank extent
and the shared Standard source checks; the template capacity is not the bank
extent. The existing Application capacity/TP-placement guard remains mandatory.
Memory layout uses the compiled output extent through the existing Application
projector.

The following is historical. Its exact-capacity selection, DP-only extent and
DP minimum are superseded by the 2026-12-09 decisions above.

## Previous DP-only policy

The canonical Standard maps retain the three confirmed DP container sizes
`0x40000`, `0x80000`, and `0x100000` for each member. When the captured DP length
matches one of these sizes, compilation selects its exact map first. Existing
owner Golden output bytes and map identities remain the comparison authority.
The six published exact route identities stay separate for map and evidence
traceability. For each Application request, one publication-bound Standard
route selection maps trusted capacities to those routes. Build, preview, and
metadata consume its selected result; classification enumerates candidates from
the same route set when the file type is still unknown. No consumer repeats the
capacity-to-route decision. A length-only request cannot select the layout
template, and any incomplete, ambiguous, or stale route set fails closed.

For another captured DP length, the profile explicitly selects that member's
`256k` map as a **layout template**. The template supplies canonical region
anchors; it does not limit the output to `0x40000`. The complete selected DP is
copied to an output of the same actual length. Only TP `[0xA000, 0x37000)` is
overlaid from the TP input. Customer information starting at `0x37000` and any
DP tail remain from the DP. Neither padding nor truncation is allowed. The
profile declares the source slot, template map, root region, expected outer
lengths, and typed `DP_NONSTANDARD_SIZE_WARNING`; the compiler and executor
remain shared with the exact routes.

An unexpected length is a nonblocking suspected-OSD advisory in accepted input
and Output Settings, not an automatic inference that OSD is present. A DP that
cannot cover a mandatory source read or output write remains an error with a
checked half-open range; for this Standard overlay, a length below `0x37000`
cannot contain the TP target. The selected TP must independently cover its
declared source range and pass its own IC Count and other input checks. Optional
DP metadata such as DPCMI naming retains its existing missing policy, including
`use-placeholder/xxxx`; absence does not become a new capacity blocker.

The Application report's optional `SourceEnvelope` records the actual output
length and the template map/capacity separately. Its `MapId` remains the
canonical map identity and must not be read as the actual output extent. The
report property is absent for exact-map runs. Nonstandard lengths do not inherit
Golden certification from the three exact capacities; they require their own
output evidence before a support claim.

General Merge has a separate authoring capacity choice. Its initial default for
these ICs is still the largest declared canonical map (`0x100000`) until the
author supplies an explicit General Merge mapping; this does not silently
select a Standard Merge map.

## Historical DP Replace decision

The dedicated DP Replace experience was retired for 1.1.10. Its earlier
exact-length base/replacement rule and 2026-08-02 owner decision remain
historical evidence, not a current Standard Merge or CtrlRAM admission path.
Canonical DP/LDC regions and customer-information facts remain available to
surviving declared experiences. See the
[experience and access policy](experience-and-access-policy.md) and
[1.1.10 retirement evidence](../ui/v1.1.10-delivery.md#dp-replace-汰除本地候選--2026-09-21).

## Required verification

- Execute the existing exact-map NT51950/NT51951 Golden cases against the
  candidate source without changing expected bytes, SHA, or difference bounds.
- Compare complete synthetic outputs against the independent byte oracle:
  initialize `[0, M)` to `0xFF`, place the whole DP and selected LDC at their own
  addresses, and include only TP `[0xA000, 0x37000)`. Include short DP, Golden
  one-byte boundaries, intermediate and longer lengths for both members.
- Accept nonempty DP below the old `0x37000` threshold while retaining TP and
  selected-empty-LDC refusals. Verify U1 warnings, per-length evidence, General
  Merge defaults, and actual output extent in the memory layout.
- Verify automatic naming with missing optional DPCMI, report provenance, and
  the package/trust/policy route identities. Synthetic results do not replace
  firmware-owner Golden evidence or the release write-range audit.
