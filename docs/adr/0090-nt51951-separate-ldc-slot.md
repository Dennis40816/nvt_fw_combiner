# ADR 0090: Separate NT51951 LDC slot

- Status: Accepted
- Date: 2026-11-30
- Owner decision amendment: 2026-12-06
- Owner adoption: 2026-12-09, for 1.3.0, the selected-LDC preservation proof as
  provenance only
- Amends: ADR 0031, Build-plan authority, decision 9, for NT51951 only
- Depends on: ADR 0089

## Context

ADR 0031 describes NT51951 LDC as packaged inside DP. The owner has selected a
separate optional LDC input for 1.3.0. A standalone production LDC fixture has
not been supplied. Existing DP/TP Golden cases do not certify a selected LDC.
Acceptance of this ADR grants no certification.

## Accepted merge rules

NT51951 LDC uses the shared exclusive merge operation, not another engine.
All selected BIN sources participate, including LDC; participation is not
restricted to DP or the fixed LDC validation window. Standard Merge places
whole DP and LDC files at their own addresses. TP retains the existing flash
`[0xA000, 0x37000)` participation from ADR 0089; the range is the coordinator's
recorded interpretation. The operation uses `0xFF` as empty/outside fill.
Output length is the longest selected whole-file length, independent of the
nominal 256K, 512K or 1024K map capacity. LDC may extend the output beyond DP.

- LDC is optional, with zero or one immutable input. Absence is valid and
  does not substitute DP or another source for LDC.
- A selected LDC shorter than `0x5D000` is refused. The existing non-uniform
  warning examines LDC input `[0x41000, 0x5D000)` only; this window does not
  restrict merge participation. Longer containers retain the size warning.
- Differing non-FF overlap values refuse the complete operation atomically.
  Equal values warn. Diagnostics and source labels retain every contributor.
- Initial-code AB exists once and LDC AB exists once. This closes cardinality,
  not bank placement or the special AB format boundary. AB execution wiring
  remains outside this Standard Merge amendment.

## Integrity and evidence

Acceptance is the merge rule plus independent comparison. Synthetic expected
output is constructed from inputs and these rules, never from the candidate
plan. Compare the entire output and its length, equal-value warnings,
different-value atomic refusal and bytes outside participating regions.
Selected LDC output is disclosed as **unverified** (未認證). Independent synthetic
comparison does not certify firmware.

The raw header/CRC fact remains `unknown`. A rule-scoped `preserve` declaration
can prove immutable provenance through one FF-initialized, conflict-rejecting
overlay for all declared sources, including a selected optional LDC. It claims
neither CRC correctness nor a header/version location. Only selected sources
appear in effective preservation provenance. No undeclared LDC version is shown.
The existing optional footer remains separately declared and disabled by default.

The owner adopted this preservation proof for 1.3.0 on 2026-12-09, as
provenance only. A selected LDC therefore produces output instead of an
`unknown` integrity refusal, and its output stays disclosed as unverified.
The proof changes output identity, so the change follows the firmware-semantic
R3 gate: firmware-owner review, exact write-range audit and the owner's
approval of the changed route pins.

## AB Merge decision, 2026-12-09

NT51951 native AB Merge accepts one optional, nonempty LDC AB image at its own addresses through the shared overlay, without a minimum/container length, uniform-content warning or replication into either bank; its CRC bytes remain unverified and preserved outside the declared combiner overwrite fields. SyntheticOracle tests exercise both-bank placement, conflicts and output growth without entering the Golden census or conferring support; Desay retains its existing plan and public selection.

## Remaining owner decisions and evidence

- The 2026-12-09 decision settles NT51951 native AB placement at the LDC image's
  own addresses without replication, with CRC bytes unverified and preserved.
  Other ICs and the Desay format retain their existing AB behavior and LDC admission.
- Decide how selection-scoped certification should retain historical no-LDC
  Golden evidence. For now retain the canonical route evidence and downgrade
  selected-LDC execution disclosure to contract-only through the shared owner.
  Other routes keep their evidence class and verification status.
- Supply standalone LDC/AB input identity and provenance, production independent
  output evidence, firmware-owner review and exact write-range audit before
  certification. Existing expected firmware bytes are unchanged.

A schedule does not waive these gates. This amendment supersedes the earlier
DP-capacity limit, fixed-window-only merge, unknown outside fill and automatic
1.3.1 fallback. NT51928, NT51950 and CtrlRAM replacement remain outside its scope.
