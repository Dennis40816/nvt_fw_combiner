# ADR 0092: Generic vendor options port

Status: Accepted

Date: 2026-12-02

Approval: the owner approved the vendor dialog design on 2026-12-02.

Amended by: [ADR 0103](0103-merge-input-footer-proposal.md)

Supersedes: the footer-only C5 selection design in
[UI data ports v1](../contracts/ui-ports-v1.md#c5-generic-vendor-options),
before any production implementation exists.

## Context

The Build confirmation needs a Vendor selection and capability rows, rather
than a footer-only switch. A dedicated footer port would make each later vendor
option require another UI boundary. Existing footer byte and method owners
remain sufficient; they do not belong in Presentation.

## Decision

Replace `IVendorFooterSession` with `IVendorOptionsSession`. Vendor and capability
declarations will be profile data. The port publishes grouped vendor choices,
ordered capabilities, typed toggle/choice settings, complete output length and
typed problems. Presentation renders those facts; Application adapts enabled
options through the existing shared planner/executor. No vendor selected leaves
the output unchanged. No vendor selection or option is saved across sessions;
a new IC or mode starts with no vendor selected.

The Build confirmation has one optional Vendor section after output settings,
defaulting to None. Feature rows appear only for a selected vendor. The footer
starts off; its method appears only while on and defaults to the published
checksum32 value. An unverified method warns in the bottom status line.
Undeclared capabilities hide the section; unavailable switches stay visible,
disabled, with a reason tooltip. The output size comes from the port.

While a dialog is open, the host keeps the IC and mode fixed, and a setting the
dialog has changed stays writable until the dialog closes, so Cancel can write
the opening values back. Cancel, Escape and close restore opening values through
the same selection and setting setters. Continue retains accepted writes.
There is no new restore mechanism.

## Implementation boundary

The port, dialog and synthetic contract/UI tests do not execute firmware.
The vendor/capability data file, schema, production adapter and Standard Merge
wiring are not built yet. Their later admission must preserve canonical method
ownership, the shared compiler/planner/executor and firmware evidence gates.
This decision neither changes output bytes nor promotes a supported route.
