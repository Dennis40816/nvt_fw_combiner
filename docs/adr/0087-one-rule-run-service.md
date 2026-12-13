# ADR 0087: One rule run service

- Status: Historical. The owner accepted the staged contract on 2026-12-09
  and retired it on 2026-12-12 before production registration. Composition
  remains the sole executor under [ADR 0003](0003-unified-composition-engine.md).
  The [UI ports](../contracts/ui-ports-v1.md) retain the editor and script contracts.
- Date: 2026-11-30
- Scope: staged 1.3.0 Application, adapter and CLI core; no production registration
- Amended by: [ADR 0093](0093-source-size-shared-evaluation-and-retirement.md), staging isolation ends with the switch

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

Application owns stage order, admission, execution through the existing processor
hook, both check policies, naming, report preparation and publication decisions.
Its staged service and stage implementation remain internal. The internal IC
adapter implements only `IRuleRunSource`: resolution, binding declarations,
snapshot capture, lowering through `IcRuleCompiler`, and canonical fact projections.
Application does not friend Infrastructure. Built-in admission must supply the current accepted compilation, exact
input identities and captured processor lease. It does not manufacture support
or trusted provenance. Executable plan digests must match the admitted current
plan before that admission can be reused. An adapter-created `RuleRunHandle` carries
the prepared lowering identity; Application neither casts nor inspects it and only
returns it to the source port. No `object` authority crosses the boundary.
This bridge is removed when IC declarations express all
admission, metadata and processor facts and the complete route parity gates pass.

Saved Rule binding projects its own steps and raw input snapshots. The base
supplies an explicit initializer and naming declaration, not its validation
block. User-check owns failure/warning classification, including later-write-wins
overlap. Unknown integrity remains fatal for every saved rule and for every plan
without an accepted host plan. A built-in rule with an unknown integrity declaration
runs only when its plan fingerprint equals the fingerprint of the accepted host plan.
That exception adds no support claim and ends when the IC files declare that the
rule preserves the original value. A missing base initializer, unsupported
space lowering or processor authority is a typed blocker. An approved user script runs only
through the script stages of ADR 0086.
Only the saved-only implementation under `Composition/UserRules` names classifier
types. The stage owner depends on `IRuleRunSavedCheckPolicy` and branches on the
resolved rule kind before requesting saved facts or invoking that policy. A
built-in check test injects a rejecting saved policy to prove this separation.

`CompositionRunService.ForRuleRun` is the sole internal bridge to its existing
input, execute, final-check, difference and report owners. `CreateReport` and the
difference helpers remain private static. Data-only input records are internal
assembly contracts; moving them out of the partial type adds no execution path.
The staged Application implementation receives the existing selected-file and
protected-destination ports. Infrastructure no longer performs naming, checks,
processor execution, report preparation or publication orchestration.

## Public boundary surface

The existing inbound `IRuleRunService` remains the caller port. One new outbound
`IRuleRunSource` port carries public immutable projections. They contain Domain
values, plain values, and the existing public host request/processor port contracts;
no Application implementation type or Profiles type crosses this boundary.

| Type | Reason |
| --- | --- |
| `IRuleRunSource` | Resolve, bind, prepare, lower and project saved layout facts. |
| `RuleRunHandle` | Typed opaque adapter identity, replacing implementation authority casts. |
| `RuleRunSourceResult<T>` | Carry stable adapter fault categories for Application terminal decisions. |
| `RuleRunDeclaration` | Carry resolved identity, rule kind, protected source path and notices. |
| `RuleRunSnapshot` | Carry immutable complete bytes, path and accepted digest. |
| `RuleRunSlot` | Compare declared slot/binding/length with captured host admission. |
| `RuleRunNaming` | Carry the declared template, locking and token sources. |
| `RuleRunNamingToken` | Project token facts, formatter and explicit unreadable fallback. |
| `RuleRunHostAdmission` | Carry the existing public request and captured processor contract. |
| `RuleRunPreparation` | Carry declaration facts and an opaque prepared handle. |
| `RuleRunLoweredPlan` | Return the sole Domain plan and declared validations. |
| `RuleRunRegion` | Project canonical addressed ranges and access kinds. |
| `RuleRunIntegrity` | Preserve the declared kind and canonical coverage without classification. |
| `RuleRunSavedFacts` | Bundle saved-only layout facts for the internal classifier adapter. |

The classifier, check evaluators, stage contracts, composition bridge and report
helpers receive no new public visibility. The compiler and Saved Rule staging
guards each admit one exact full relative adapter path, assert its existence and
reject adapter references outside its own implementation, including composition
roots. No production root selects any staged run service or adapter.

`CompiledOutputNameResolver` remains the template owner. Standard rule runs use
the captured injected local run date. Existing callers also use
the local date of one captured clock read since the owner decision of 2026-11-30.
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
removes the no-registration guards. The switch pull request lists the deletion
inventory and the counts at its own head. Retained editing/inspection contracts
move to their existing owners before their last caller is removed.

## Risks and unresolved gates

- Standard and CtrlRAM Replace layouts reference unknown `header-crc` integrity.
  At source `982a98ec7b8a7b285fa4c80852c6b956de347859`, recounting finds 163
  `integrity-refs` lines across nine IC files, rather than the brief's 164.
  Plan equality is not execution admission; full output parity for both routes
  awaits an owner contract. The unchanged `rule.integrity.unknown` decision is
  isolated in `UnknownIntegrityBlocker`; the three dependent CtrlRAM test
  assertions remain unchanged. See the [integrity gap record](../handoff/bugs/BUG-20261130-standard-rule-integrity-contract-gap.md).
- V1 Saved Rules without a base do not declare blank versus clone. No default
  is invented. Canonical physical-space references need supported lowering.
- Bank/DiffDLM preparation, AB token provenance, full metadata extraction and
  certified external-tool output evidence remain route-specific switch gates.
- An arbitrary loose report path and BIN have no shared atomic transaction in
  the existing writer. `rule.report.atomic-target-required` refuses both.
- Synthetic identity-processor tests do not certify real CRC/header bytes.
  The host must build, run the affected tests, review the combined source and
  execute all required Golden cases before the production switch.
