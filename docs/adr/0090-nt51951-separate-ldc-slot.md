# ADR 0090: Separate NT51951 LDC slot

- Status: Accepted for the Standard Merge amendment; remaining proposal unchanged
- Date: 2026-11-30
- Amended: 2026-12-04, firmware-owner decision at 10:06
- Proposes to amend: ADR 0031, Build-plan authority, decision 9, for NT51951 only
- Depends on: ADR 0089
- Historical proposal deadline: 2026-12-02; the amendment below supersedes its Standard Merge scope

## Accepted Standard Merge amendment (2026-12-04)

The firmware owner authorized the following R3 implementation for NT51951
Standard Merge at 256K, 512K and 1024K. It supersedes the historical proposal's
fixed LDC window, LDC-free DP requirement and deadline for this scope.

1. Copy DP and overlay the existing TP slice exactly as before. Only the new
   optional LDC input uses whole-file, address-aligned exclusive merge against
   that completed image, before the existing post processing.
2. For actual file length `L` and resolved output capacity `C`, read
   `ldc-input:[0,L)` and the current `output-image:[0,L)`. The declared overlay
   write range is `output-image:[0,L)`. Require `0 < L <= C`; an oversized tail
   fails even when it contains only `0xFF`. No fixed window, truncation or
   ignored tail applies to LDC.
3. `0xFF` contributes nothing. Equal non-`0xFF` bytes retain the existing Domain
   warning; different non-`0xFF` bytes fail atomically without output. `0x00`
   remains data. Filling outside real LDC content is still undecided.
4. Without LDC, retain the existing plan, bytes, write ranges and executable
   fingerprint. Verify the complete declared template fingerprint before
   binding actual LDC length through the existing compiler and input contracts.
5. LDC adds no CRC. Existing header treatment and post-processing order remain.
   The original no-LDC preservation proof cannot certify a new header source;
   selected LDC retains unknown integrity wherever evidence is absent.
6. Public Desktop and CLI selection gates remain closed. This implementation
   does not certify a new LDC Golden or promote support. AB remains L2b under
   its existing declarations; CtrlRAM and DP Replace retain their contracts.

The canonical declarations and compiler own this behavior. Synthetic byte
oracles, unchanged no-LDC executable fingerprints and the existing NT51951
Standard Merge Golden are the local regression gates. Independent review,
firmware-owner evidence and release gates still apply.

## Historical proposal (2026-11-30)

### Context

ADR 0031 says: "Unlike NT51928, LDC is already packaged inside each IC's DP
payload and therefore creates no separate CtrlRAM or DP input." This proposal
would replace that statement for NT51951 with a separate declared LDC input.
The NT51950 statement and all other ADR 0031 decisions remain outside this proposal.
ADR 0031 is retained unchanged while this proposal awaits evidence and acceptance.

The 2026-11-30 MR-1 TP/DP inventory found no declared NT51951 LDC range and no
case labelled LDC. Its five NT51951 cases include three direct cases: Standard
512K, CtrlRAM single and CtrlRAM cascade. Their existence does not prove LDC
content or a separate input contract.

### Proposed decision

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

### Open evidence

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

### Schedule and acceptance

The required data must arrive by 2026-12-02. If it does not, move this adoption
to release 1.3.1. A date does not waive evidence, accepted contracts, firmware-owner
review, exact write-range audit or complete Golden execution. Acceptance must
record the supplied facts in their canonical owners before route wiring.
