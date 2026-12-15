# ADR 0003: Use one composition engine for Merge and Replace

- Status: Partially superseded by ADR 0099 for General Replace only; otherwise Accepted for repository bootstrap
- Date: 2026-06-25
- Owners: Product owner + architecture owner + firmware reviewer
- Amended by: ADR 0015; issue #253 plan-only readiness exception

## Context

Standard Merge, AB Merge, General Merge, DP Replace, CtrlRAM Replace, and General Replace all initialize and mutate firmware images. Separate executors would duplicate range checks, overlap semantics, processors, reporting, and output atomicity.

## Decision

Implement one typed `CompositionEngine` and one operation algebra. The fundamental output initialization split is:

- Merge creates a blank image of declared capacity and fill byte.
- Replace clones exactly one required reference/base image.

After initialization, every experience compiles to the same deterministic `CompositionPlan`, checked mutation API, external-processor port, validation engine, report contract, and atomic output writer.

ADR 0015 amends this decision for profile v2 and AB work-buffer requirements. Every mutable
address space, including the final output and TPA/TPB work buffers, has exactly one engine-owned
blank or immutable-source clone initializer. Callers cannot seed mutable buffers. Exactly one
mutable space is selected as final output.

The compiler returns one atomic `CompiledComposition` around the sole `CompositionPlan`, resolved
map/profile identity, validators, output policy, promotion verdict, and fingerprint. Application
Preview/Build accepts that compiled artifact rather than independently supplied plan and profile
metadata.

The operation algebra may add one closed, generic checked scalar transform for data-dependent
relocation. It is executed and traced by the same engine and cannot dispatch IC-specific code or
an arbitrary expression language.

Experience identifiers are catalog/UI/profile-policy metadata:

```text
standard-merge
ab-merge
general-merge
dp-replace
ctrlram-replace
general-replace
```

The executor must not branch on these identifiers. General modes produce normal `copy-range` or `replace-range` operations from typed `explicitMappings`; they do not execute scripts or bypass the profile compiler.

### Plan-only readiness amendment

General Replace may project one explicit diagnostic Preview before execution
when accepted mappings require POSTBUILD but the exact Parent stage authority
or its declared runtime dependency is unavailable. This projection is not a
partial execution: it never calls `CompositionEngine`, clones/mutates the
Reference, invokes a processor, creates output bytes, or claims final
Header/CRC/hash validity. It may create only the labelled plan-only workbench
report defined by the report contract.

Build availability resolves through the Application-owned typed readiness use
case before any run/report object is created. A disabled Build therefore
returns its highest-priority blocker without a Run Report. The current
workflow-facing `bool build` adapter may remain only until every General
Replace CLI and Presentation caller consumes the typed Preview/Build action
result; issue #254 owns deletion of that adapter and its workflow-specific
branching. This amendment does not enable any TP/POSTBUILD execution route or
change processor authority.

## Consequences

### Positive

- One byte-execution semantics and one safety surface.
- Merge/Replace differences remain stable and explicit.
- Persona UX and customer-specific layouts do not create one-off engines.
- Every byte change receives the same trace, validation, and processor policy.

### Trade-offs

- The profile/compiler and canonical region model must precede most UI behavior.
- The mapping editor needs strict round-trip and plan validation.
- Convenience behavior must be modeled as experience policy or profile data, not hidden code.

## Verification

- Architecture tests prohibit mutation logic in UI/CLI and workflow-specific executors.
- Blank initialization contains only fill bytes before operations.
- Reference initialization is byte-identical to the immutable base before operations.
- Every mutable address space has exactly one valid initializer and no caller-provided seed.
- Exactly one mutable address space is selected as final output.
- Checked scalar relocation rejects width, byte-order, expected-before, and overflow violations.
- Preview/Build rejects a changed compiled fingerprint, map/profile revision, or normalized input.
- Equivalent compiled operations produce equivalent output regardless of authoring experience.
- Property/contract tests cover bounds, overlap, ordering, access policy, processors, and failed-run atomicity.
- Missing Parent-stage and missing runtime-tool blockers remain distinct; only
  explicit Preview creates the plan-only report, while disabled Build creates
  no report or output.
