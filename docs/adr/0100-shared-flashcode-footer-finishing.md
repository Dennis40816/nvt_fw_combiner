# ADR 0100: Shared FlashCode footer finishing

- Status: Accepted for item 55 slice 2 on the 1.3.0 development line
- Date: 2026-12-15
- Authority: owner's item 55 slice 2 brief and catalog `NfcInxFooter` policy
- Risk: R3; firmware-owner review and independent byte evidence remain integration gates
- Amends: ADR 0092 implementation boundary and ADR 0037 A FlashCode byte identity, only for explicit footer intent
- Amended by: [ADR 0103](0103-merge-input-footer-proposal.md)

The active ADR index records the affected predecessors and successor. The owner's
brief prohibits appending to old ADRs, so the predecessor files remain unchanged.
ADR 0037 retains delivery eligibility, source ranges, optional delivery and all
footer-off byte identity rules; only footer-on A file identity changes here.
ADR 0092 retains the vendor port and dialog contract; only its old implementation
boundary is replaced. Session wiring remains outside this slice.

## Decision

Resolve the optional vendor declaration once, independently of payload compilation.
Standard Merge, AB Merge, retained Replace outputs and Customized/General Merge
keep their accepted plan, immutable inputs, initialization, mappings, processors
and validations. After payload validation and Replace difference admission,
Application calls the existing Domain footer owner as one shared finishing step.
No footer intent returns the same complete output bytes.

AB extracts the A-side payload from the accepted main payload, then finishes
main and A separately over their complete respective payloads with the same
captured local run time. The delivery SourceRange remains a range in the
accepted main payload. Receipts hash and size the complete finished files.
Mandatory TPFW and Dummy intermediates retain their existing roles. A TP-only
primary cannot enable a FlashCode footer.

Use the catalog feature's `filename-mark` for the `_INX` suffix before the
extension. Apply it to automatic and custom main/A names and bundle previews
before destination checks. One naming owner handles every call site; repeated
preparation of an already marked name keeps one mark. The accepted payload plan
and its compilation identity do not change when footer intent changes. The
report records the appended footer mutation and finished output identity.
Replace comparisons and inspection byte ranges describe the accepted payload;
their run identity still names the complete finished output in the report.

Production vendor declarations carry explicit verified IC/workflow/method
combinations. Only NT51929 Standard Merge/checksum32 has direct byte evidence.
All other combinations remain unverified. Synthetic calculations do not promote
them. The feature default remains off and route support is unchanged.

## Scope and evidence

Remove the footer lowering from the compiler, together with the Standard Merge
`vendor-footer` setting and post step that fed it. Retain the shared Domain
algorithm and mutation owner. Turn the catalog feature `NfcInxFooter` on for the
ICs that declare the footer. Keep the current input readers, CLI option,
Presentation and production vendor-session wiring outside this slice. General
Replace remains retired under ADR 0099.

## Capability identity re-pin

Every capability fingerprint of an IC-file route includes the IC tree digest
(ADR 0046), so any change to an IC file moves all of them. This change therefore
re-pins the canonical policy, the output baseline recipes, the Golden manifest
and its nvt-testdata mirror once. Only identity values change; no mapping,
processor, validation or output byte changes.

A TP-only CtrlRAM work route writes no FlashCode. The footer declaration therefore
lists no `-tp-work` route, so a request on one resolves to
`profile.ic.vendor-footer.route-not-declared`.

Narrow tests cover complete off/on outputs, immutable reference and replacement
ranges, AB independent footers and receipts in loose/bundle delivery, filename
preflight and declared verification projection. The local evidence and remaining
integration gates are recorded in the pull request.
