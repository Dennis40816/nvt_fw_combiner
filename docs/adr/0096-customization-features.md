# ADR 0096: Declare Customization Features in the IC catalog

- Status: Proposed
- Date: 2026-12-12
- Decision source: owner directions for NFC v3 item 54A on 2026-12-12
- Amended by: [ADR 0103](0103-merge-input-footer-proposal.md)

## Context

A feature can apply to several ICs, workflows and processing stages. Per-route
switches would repeat the same decision and could accidentally disable a
required correction. The catalog needs one searchable declaration per feature.
The existing profiles still determine whether an operation can run.

## Decision

Use [customizations.yaml](../../profiles/ic-files/catalog/customizations.yaml)
and the closed [catalog schema](../../profiles/ic-files/schema/routes.schema.json).
An empty route list carries the feature table without publishing a route.
Profiles validates the declarations in the captured YAML tree, resolves IC
membership and shares immutable Domain definitions. The existing Infrastructure
IC publication hands them to Application. Application resolves each applicable
declaration once and returns its state by IC and scope. Only optional features
accept a per-IC default. User overrides are inactive.

The owner specified five rules.

1. List every mandatory NVT feature with `default: "required"`. It stays on
   wherever applicable, even if a switch requests otherwise.
2. `NfcInxFooter` covers every supported workflow producing a FlashCode.
   `ics: ["*"]` spans declared members and grants no additional support.
3. When Replace loads a file with a footer, prompt and preselect the original
   method.
4. For AB, compute the main FlashCode footer and the A-side FlashCode footer
   separately over their respective contents.
5. Ask explicitly on the output page each time a FlashCode is produced. Never
   remember the previous choice. Mark the filename with INX only for an output
   carrying a footer. The CLI requires an explicit option to add one.

## Consequences and migration

Item 54A leaves `NfcInxFooter` disabled. No execution, inspection, confirmation,
delivery, CLI or naming code consumes the states. The table adds an embedded
source and changes tree and receipt identity under [ADR 0088](0088-embedded-ic-file-receipt.md).
It changes no firmware bytes, write ranges, workflow support or plan pins.

Keep [ADR 0072](0072-event-buffer-format-configuration.md) in force for Event
Buffer configuration. [ADR 0092](0092-generic-vendor-options-port.md),
[C5](../contracts/ui-ports-v1.md#c5-generic-vendor-options) and the current
[delivery contract](../../SPEC.md) continue to govern the existing dialog.
Items 54B and 55 must reconcile those contracts before replacing the vendor
port or enabling delivery. Preserve [ADR 0037](0037-perfect-family-ab-a-flashcode-delivery.md)
eligibility for the optional A file.

Exercise schema failures, unique IDs, member references, override precedence,
scope lookup and the embedded inventory. Review source identity changes
separately from executable plan fingerprints and Golden expectations.

## Rejected options

Duplicating configuration across routes or introducing a plugin pipeline would
add ownership and execution paths for decisions the catalog and existing
planner already support.
