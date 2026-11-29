# ADR 0087: One rule run service

- Status: Proposed
- Date: 2026-11-30
- Scope: staged 1.3.0 Application, adapter and CLI core; no production registration

## Context

The mode front ends and command handlers repeat run preparation and asynchronous
publication decisions. Built-in rules and v1 Saved Rules need one use case while
retaining their different check policies. The existing IC compiler produces
staged plans, not supported runtime capabilities.

## Decision

`IRuleRunService` is the common CLI and future GUI port. A run carries immutable
rule references, declared input/option identities, destination and consent.
Resolution, binding, admission, compilation, execution, checks, naming, report
preparation and publication have typed calls and terminal outcomes. No caller
classifies exception text. Infrastructure translates existing port exceptions.

One `AuthoringRevision` identifies a run. Stage adoption and final publication
share a gate. Late results are discarded; a new run waits for a publication
already in progress. The final atomic publisher returns the authoritative
receipt. Cancellation after that receipt cannot become a failed/cancelled run.
All fallible report preparation precedes publication.

The internal IC adapter alone joins rule lowering with the existing processor
hook. Built-in admission must supply the current accepted compilation, exact
input identities and captured processor lease. It does not manufacture support
or trusted provenance. Executable plan digests must match the admitted current
plan before that admission can be reused. This bridge is removed when IC declarations express all
admission, metadata and processor facts and the complete route parity gates pass.

Saved Rule binding projects its own steps and raw input snapshots. The base
supplies an explicit initializer and naming declaration, not its validation
block. User-check owns failure/warning classification, including later-write-wins
overlap. Unknown integrity remains fatal. A missing base initializer, unsupported
space lowering or processor authority is a typed blocker. Scripts remain refused.

`CompiledOutputNameResolver` remains the template owner. Standard rule runs use
the captured injected local run date. Existing callers retain their UTC behavior.
Missing AB bank token sources are blockers. Plan audit fingerprints reuse the
Domain serializer, excluding authoring ids, sequence numbering, reasons and
provenance while retaining execution order and processor contracts. This digest
is separate from compilation/support identity.

## What stays

The sole operation model and `CompositionEngine`, v1 reader/binder, user-check
classifier, built-in input/final-output/difference evaluators, processor staging
and protected atomic writer stay. Existing commands, GUI behavior, profiles,
expected bytes and composition roots are unchanged by this staged addition.

## What the switch deletes

After admission and route gates pass, the switch replaces the four mode front
ends and shared authoring orchestration, five old CLI entry paths and mode GUI
launch orchestration. It registers `run` and the shared Application port and
removes the no-registration guards. The deletion inventory and current counts
are in the [lane report](../../report-nfc-g2-run.md). Retained editing/inspection contracts move to their
existing owners before their last caller is removed.

## Risks and unresolved gates

- Standard IC sources declare unknown header integrity. Plan equality is not
  execution admission; full Standard output parity awaits an owner contract.
- V1 Saved Rules without a base do not declare blank versus clone. No default
  is invented. Canonical physical-space references need supported lowering.
- Bank/DiffDLM preparation, AB token provenance, full metadata extraction and
  certified external-tool output evidence remain route-specific switch gates.
- An arbitrary loose report path and BIN have no shared atomic transaction in
  the existing writer. `rule.report.atomic-target-required` refuses both.
- Synthetic identity-processor tests do not certify real CRC/header bytes.
  The host must build, run the affected tests, review the combined source and
  execute all required Golden cases before the production switch.
