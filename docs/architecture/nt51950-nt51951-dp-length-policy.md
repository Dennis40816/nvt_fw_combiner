# NT51950/NT51951 DP Length Policy

Source: `IC_FlashMap.xlsx`, sheet `51950 DP Perspective`; owner decision recorded
in the [1.1.10 delivery checklist](../ui/v1.1.10-delivery.md#dp-大小與-warning-設計)
on 2026-09-23. This document describes Standard Merge. AB Normal has its own
bank operations and needs separate admission and output evidence.

## Standard overlay amendment, 2026-12-05

The owner authorized one `ExclusiveMerge` over all selected inputs at their
own addresses. Initialize output-image `[0, M)` to `0xFF`, with `M` the maximum
captured whole-file length of all selected inputs, before normalization. DP
participates as a complete file. TP participates in
flash `[0xA000, 0x37000)` as the coordinator's interpretation; the owner did not
state that range word for word. FF contributes no value, equal non-FF values
warn, and different values fail atomically without output. No new CRC or
integrity step is introduced; AB Merge remains outside this change.

The 2026-12-10 amendment of [ADR 0090](../adr/0090-nt51951-separate-ldc-slot.md)
removes LDC from this overlay for 512k and 1024k. There a selected NT51951
LDC is pasted after it, at the same flash addresses, only in the primary
windows chosen by the TP IC count. It does not extend the output, and its tail
is ignored. The 256k route keeps the 1.2.1 rule: a selected LDC joins this
overlay as a complete file and can extend the output.

The three canonical DP capacities, nonstandard-DP template selection, input
checks, naming and length warnings remain. The source envelope must distinguish
captured DP length from actual output length: a longer TP does not make
the DP longer. Necessary source reads must fit their own sources; output writes
must fit `M`. The old DP-only `0x37000` output-target minimum does not apply
when another selected input supplies the required output extent.

For 512k and 1024k, a selected LDC must cover `0x5E000` bytes and has no
uniform-content check; ADR 0090 records the windows and the refusals. The
256k route keeps the 1.2.1 `0x5D000` minimum and fixed-window uniform check.
Both existing Golden cases require
complete comparisons with unchanged expected bytes. Other capacities,
nonstandard lengths, long TP, selected LDC and N-input tests use independent
complete-output oracles and confer no Golden certification. Closed public
gates stay closed. Public authoring forwards the complete captured input batch
to the same compiler after selecting its existing exact route. All six Standard
routes without LDC carry the binding-scoped DP/TP preservation proof of
[ADR 0089](../adr/0089-exclusive-merge-step.md), so a longer TP extends the
output and keeps the input header and CRC content. The proof creates no
verification or recomputation duty and claims no verified CRC. Raw layouts stay
`unknown`. A selected LDC joins the same preservation proof through its bounded
same-address copies and is disclosed as unverified
([ADR 0090](../adr/0090-nt51951-separate-ldc-slot.md)). Metadata admission and
the complete template plan pin remain mandatory. A DP that does not cover its required source views is
still refused, whatever length the other inputs add to the output.

The following describes the previous DP-only extent and last-writer TP policy;
those parts are superseded by this amendment. The retained map selection,
advisory, metadata and evidence rules continue to apply.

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
- Compare complete synthetic nonstandard outputs: length equals captured DP;
  every byte outside TP `[0xA000, 0x37000)` equals that DP; TP bytes equal the
  selected TP source. Include both members and lengths just beyond exact maps.
- Reject a DP shorter than a necessary source/output range. Verify captured
  nonstandard inputs show the warning before Build and exact inputs remain Ready.
- Verify automatic naming with missing optional DPCMI, report provenance, and
  the package/trust/policy route identities. Synthetic results do not replace
  firmware-owner Golden evidence or the release write-range audit.
