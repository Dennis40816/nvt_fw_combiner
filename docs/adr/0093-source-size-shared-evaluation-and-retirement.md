# ADR 0093: Aggregate source size, one shared evaluation, same-batch retirement

- Status: Accepted
- Date: 2026-12-12
- Owner decision: 2026-12-12 08:40 (Asia/Taipei), approval of the rule
  corrections from the 1.3.0 rules root-cause review
- Risk: R2 governance text; no firmware, profile, range, output byte,
  processor, schema or release change
- Amends: [ADR 0080](0080-governance-reset.md#size-and-agent-instructions)
  item 17; [ADR 0069](0069-input-diagnostic-evidence.md) decision 2, last
  sentence; [ADR 0087](0087-one-rule-run-service.md) staging isolation;
  [ADR 0088](0088-embedded-ic-file-receipt.md) delete-PR split and the
  2026-12-05 cleanup amendment

## Context

A review of 1.3.0 at `549059c1a` traced most source growth to rules that let a
new implementation merge before its wiring and before the old path left:

- ADR 0080 item 17 blocks growth only in aggregates of 2,000 or more nonblank
  lines. Everything else gets one advisory report, so total size has no gate.
- ADR 0069 decision 2 has the inspector and the runtime each call the same
  evaluator. Both ends then evaluate the same input twice in one use case.
- ADR 0087 and ADR 0088 keep the staged path apart from production and defer
  deletion to separate later changes. The parallel period has no end inside
  the switch change.

## Decision

### 1. Aggregate source size (replaces ADR 0080 item 17)

- Count nonblank lines in tracked `src/**/*.cs` and `src/**/*.axaml`, once per
  file.
- Compare every source pull request with its merge base. The pull request
  reports the base total, the head total and the net change.
- A size-reduction change must lower the total and preserve results.
- Feature growth follows the existing owner review policy.
- Large type aggregates are reported as diagnostics. They are not a separate
  limit.
- No new hand-maintained baseline is created.

### 2. One shared evaluation (replaces the last sentence of ADR 0069 decision 2)

Inspection, execution and reporting consume the same evaluation result for an
unchanged binding. Preserve issue identity and diagnostic evidence.

The rest of ADR 0069 decision 2 stays: one single-pass typed result and the
exact `CompositionIssue` instance. From the replaced sentence, the ban on
matching issues by code, message or operation also stays.

### 3. Same-batch retirement (amends ADR 0087 and ADR 0088)

- The switch migrates production callers and removes displaced paths.
- Keep required historical comparisons in the test project.
- Retain shared implementation until its last caller migrates.

For ADR 0087, "No production root selects any staged run service or adapter"
applies only while the service is staged. The switch change removes that
restriction together with the no-registration guards.

For ADR 0088, the switch change removes the old bundle manifests, trust index,
prebuilt pack, materializer, build admission identity and obsolete package
checks once production callers are gone. A separate delete pull request is not
required. The 2026-12-05 cleanup amendment keeps its deletion points, but a
removal no longer has to be its own change after the switch.

## Implementation timing

This ADR changes rule text only. The executable gates change with the refactor
pull requests after the 1.3.0 release on 2026-12-18:

- `scripts/code_size_policy.py` and `scripts/validate_repository.py` move to
  the aggregate base/head comparison. Until then they keep enforcing the
  large-aggregate limit of ADR 0080 item 17.
- Architecture tests that pin source text, method call counts or staging
  isolation are replaced by behavior and dependency-boundary tests in the same
  changes that touch their subjects.
- The test-class size limit of
  [ADR 0079 section 7](0079-test-architecture.md#7-class-size-naming-and-mechanical-splits)
  stays unchanged. A later decision may align it with this rule.

## Consequences

- A pull request can no longer grow total source silently below the large-type
  threshold.
- A consumer that needs evaluation facts receives them from the shared result
  instead of a second evaluation.
- A migration closes in the change that moves its last caller.
