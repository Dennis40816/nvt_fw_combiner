# Architecture Decision Record Lifecycle

Read [the ADR index](INDEX.md) for the Current and Archived decision lists.

ADR files are immutable decision history, but their current authority must be
unambiguous. Do not delete an ADR merely because a later decision replaced it,
and do not use `Ignored` as a status: it does not say whether the decision was
rejected, implemented and retired, or still used by compatibility callers.

Use these lifecycle states:

- `Proposed` — under review and not yet implementation authority.
- `Accepted` — current authority within its stated scope.
- `Deprecated` — still present for compatibility, but no new caller may adopt
  it; the ADR must name the migration target and deletion gate.
- `Partially superseded` — a later ADR replaced named decisions while the
  explicitly listed remainder stays current.
- `Superseded` — retained as history only; the status must link the successor.
- `Historical` — records a completed milestone or program without defining
  current implementation authority.

When a later ADR changes an earlier one:

1. the later ADR declares `Supersedes` or `Amends`;
2. the earlier ADR receives the reciprocal `Superseded by` or `Amended by`
   link;
3. partial replacement names both the retired and retained decisions;
4. callers migrate under the later ADR's evidence and compatibility gates
   before the earlier ADR becomes fully `Superseded`; and
5. a status-only cleanup never changes firmware behavior, ranges, processor
   authority, schemas, or release claims.

Rejected alternatives remain inside the deciding ADR's `Rejected options`
section; they do not require separate `Ignored` ADR files.

Toolchain configuration publication is recorded in
[ADR 0073](0073-toolchain-runtime-selection.md); its separately admitted
executable-trust and deployment work must not be mistaken for completed
configuration-only evidence.

The NT51925-only restoration of Standard Merge and CtrlRAM Replace is recorded
in [ADR 0084](0084-restore-nt51925-standard-merge-and-ctrlram-replace.md).
The owner accepted isolated NT51925 map, family and candidate bundles. Following
the owner direction of 2026-10-14 01:20, PR4b opens the nine routes for
unverified candidate authoring through the owner's R3 approval; every output
name keeps `_UNVERIFIED`. Support promotion and independent firmware/Golden
evidence remain pending.

[ADR 0088](0088-embedded-ic-file-receipt.md) records the owner's 2026-11-30
Choice A for embedded IC custody. The reviewed release binds the IC files,
loader and receipt to the executable. Production switching and old-format
deletion remain separate gates; the outer release inventory stays.

[ADR 0046](0046-capability-and-compilation-fingerprint-boundary.md#ic-runtime-plan-specialization)
records the current IC runtime specialization, request limits, refusals and pins.

[ADR 0089](0089-exclusive-merge-step.md) records the exclusive merge mechanism.
The owner cancelled broad Standard Merge adoption on 2026-12-15 at 16:02;
NT51951 256k with LDC remains the sole default exclusive route pending the owner's paste decision.

[ADR 0090](0090-nt51951-separate-ldc-slot.md) adopts a separate optional
NT51951 LDC slot for 1.3.0 and a scoped amendment to ADR 0031. The owner
adopted its selected-LDC preservation proof as provenance only on 2026-12-09;
a selected LDC is disclosed as unverified. The 2026-12-10 amendment pastes
only the flash-map primary LDC windows, chosen by the TP IC count, in the
512k and 1024k Standard routes; 256k keeps the whole-file exclusive step to avoid erasing DP bytes with LDC `0xFF`.
ADR 0085 remains unallocated.

[ADR 0015](0015-canonical-firmware-map-and-compiled-composition.md) reinstates
current-parent-only inspection for 1.3.0. The earlier NT51926 exception in
[ADR 0091](0091-saved-rule-earlier-published-parents.md) ended on 2026-12-12.

[ADR 0092](0092-generic-vendor-options-port.md) records the accepted generic
vendor options port and Build confirmation design of 2026-12-02, replacing
the footer-only seam before production implementation. Profile data/schema
and Standard Merge wiring remain future work.
