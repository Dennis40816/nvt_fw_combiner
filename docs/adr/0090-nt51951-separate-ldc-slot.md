# ADR 0090: Separate NT51951 LDC slot

- Status: Proposed
- Date: 2026-11-30
- Proposes to amend: ADR 0031, Build-plan authority, decision 9, for NT51951 only
- Depends on: ADR 0089
- Schedule amendment: 2026-12-05; LDC work belongs to 1.3.0, with public gates retained

## Context

## Standard Merge decision, 2026-12-05

For NT51950 and NT51951 Standard Merge, the owner selected the shared overlay
rule in [ADR 0089](0089-exclusive-merge-step.md#standard-merge-amendment-2026-12-05).
Every selected input participates in the same operation at its own addresses.
The default participation is the complete file; TP uses flash
`[0xA000, 0x37000)` as the coordinator's interpretation, not an owner-verbatim
range. Output length is the maximum captured selected whole-file length and
initial fill is `0xFF`. LDC remains optional and participates as a whole file.
It can extend the output; the former LDC-at-most-DP assumption is superseded.

Existing input checks remain, including the LDC minimum length and uniform
check of its fixed window. These checks do not limit merge participation to
that window. Removing either check needs a separate owner decision: it would
respectively admit shorter files or stop warning on uniform window contents.
No new CRC step or integrity fact is introduced. Public LDC gates remain
closed until their declared evidence and integrity requirements pass. AB is
outside this amendment. LDC is scheduled for 1.3.0; a date grants no support.

The proposal below records the earlier boundary. Its DP-bound capacity,
fixed-window-only participation and 1.3.1 fallback are superseded for Standard
Merge only; its outstanding independent firmware evidence remains outstanding.

### Original context

ADR 0031 says: "Unlike NT51928, LDC is already packaged inside each IC's DP
payload and therefore creates no separate CtrlRAM or DP input." This proposal
would replace that statement for NT51951 with a separate declared LDC input.
The NT51950 statement and all other ADR 0031 decisions remain outside this proposal.
ADR 0031 is retained unchanged while this proposal awaits evidence and acceptance.

The 2026-11-30 MR-1 TP/DP inventory found no declared NT51951 LDC range and no
case labelled LDC. Its five NT51951 cases include three direct cases: Standard
512K, CtrlRAM single and CtrlRAM cascade. Their existence does not prove LDC
content or a separate input contract.

## Proposed decision

Treat NT51951 LDC as a separate slot only after the firmware owner supplies and
accepts its input, placement, integrity and output evidence. Lower its accepted
window through the shared exclusive merge operation. Do not infer any range,
CRC, version, topology or capacity rule from another IC or from filenames.

The LDC slot is optional (owner, 2026-11-30: "LDC should be selectable as none"
for every route that has an LDC input):

- When no LDC file is selected, the merge runs without an LDC slot and raises no
  error or blocking issue. The LDC window keeps the fill value that the route
  declares for its output. No byte of another slot is read in its place.
- The LDC selection does not change the output capacity of NT51951 unless the
  firmware owner supplies that rule.
- When an LDC file is selected but is structurally invalid, the route refuses it.
  It never treats the file as absent.

NT51928 already follows this rule. Its Standard Merge LDC slot has
`required: false`, and ADR 0043 selects the 256K form without LDC and the 512K
form with LDC. This proposal does not change NT51928.

No production route, profile, IC file or expected firmware bytes change under
this proposal. Until acceptance, the existing contract remains in force.

## Open evidence

- An LDC-free DP BIN, or an owner-defined rule for removing packaged LDC.
- A standalone NT51951 LDC BIN.
- LDC flash ranges for 256K, 512K and 1024K, and each applicable AB bank.
- LDC header, CRC and version rules, including an explicit no-integrity
  declaration if that is the actual contract. Unknown is not none.
- Complete expected merged output and independent provenance.
- Output-capacity authority when DP is no longer the full-image container.
- AB slot cardinality, bank placement, relocation and the effect on B-bank CRC.
- Direct NT51951 AB Golden evidence and 256K / 1024K Golden evidence.
- The fill value that each NT51951 route uses for bytes that no slot supplies. The
  current NT51951 Standard Merge profile fills 0x00 and the AB Merge profile fills 0xFF.
- The proof that a DP BIN has no data in the TP area.
- Resolution of the inventory's NT51928 evidence discrepancy: ADR 0043 says no
  complete Golden exists while a case is marked directGolden. Its shared full
  image used as DP and LDC does not prove a standalone LDC input.

## Schedule and acceptance

The required data must arrive by 2026-12-02. If it does not, move this adoption
to release 1.3.1. A date does not waive evidence, accepted contracts, firmware-owner
review, exact write-range audit or complete Golden execution. Acceptance must
record the supplied facts in their canonical owners before route wiring.
