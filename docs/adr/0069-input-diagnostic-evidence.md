# ADR 0069: Application Input Diagnostic Evidence

- Status: Accepted
- Date: 2026-09-06
- Risk class: R2
- Supersedes: None
- Superseded by: None
- Amended by: [ADR 0093](0093-source-size-shared-evaluation-and-retirement.md), last sentence of decision 2

## Context

The compiled input-load evaluator already determines whether a profile-declared
source range is unreadable, outside the supplied input, or a repeated-byte
placeholder. The input inspector and composition runtime both consumed that
evaluator but retained only independently observed `CompositionIssue` values.
Consequently, the durable Application Preview/Build report could disclose the
issue but could not bind a compact UI detail to the declared range, observed
length, or repeated byte without recalculating profile facts in Presentation.

This report projection must remain path-free and must not turn a diagnostic
detail into an admission, profile, severity, or execution rule.

## Decision

1. `Application.Composition.InputDiagnosticEvidence` is the immutable,
   path-free evidence projection. It contains a compiler-declared address
   space, optional observed length and required half-open end, optional exact
   `ByteRange`, and at most one repeated byte. It retains no raw source path
   or source contents.
2. `CompiledInputLoadValidationEvaluator` returns one single-pass typed result
   containing the exact `CompositionIssue` instance and optional evidence for
   its first failing uniform candidate. A uniform finding names that candidate
   range and `candidate[0]`, never the whole BIN. Inspector and runtime each
   call the same evaluator and consume that call's issue/evidence together;
   neither starts a second evaluation or byte scan within the same use case to
   recover diagnostic facts, nor does the runtime match issues by code,
   message, or operation.
3. Existing source-view incomplete length evaluation emits the observed length
   and required end. It includes a source range only when the compiler exposes
   one exactly.
4. `CompositionRunReport.InputDiagnostics` is optional and contains immutable
   `InputDiagnosticSummary` entries. Each summary carries a zero-based index
   into that report's final `Issues`, the compiler-declared slot id, and the
   evidence. Report construction rejects null, duplicate, or out-of-bounds
   indexes; the runtime rejects an associated issue that is not the same object
   instance occurring exactly once in its final issue list.
5. Empty diagnostics normalize to `null` and use
   `JsonIgnore(WhenWritingNull)`. The field is available only on real
   Application Preview/Build reports. Diagnostic previews, UI blocked-state,
   profiles, `BlocksBuild`, severity, output bytes, ranges, output naming, and
   canonical `composition-report-v1` remain unchanged.

## Considered options

1. Have Presentation inspect bytes or rediscover ranges from issue codes.
2. Start a second evaluator invocation or byte scan within one inspection/run
   solely to recover diagnostic facts after the primary evaluation.
3. Extend the existing evaluator with immutable evidence and project it by
   exact issue identity.

Option 3 is selected. Options 1 and 2 create duplicate semantic paths and
cannot safely distinguish equal-looking issues.

## Consequences

- Compact UI cards and report details can render compiler-owned, bounded input
  facts with defensive parsing of optional historical JSON.
- Older reports preserve their output shape because `InputDiagnostics` is
  omitted when no evidence exists.
- The public Application report constructor rejects invalid evidence state;
  callers must supply a nonblank slot, a nonnegative unique in-bounds index,
  and nonempty evidence/range facts.
- This ADR grants no firmware support, profile, golden, processor, or release
  authority.

## Verification

- Application tests cover source-view incomplete actual/required facts;
  warning and error uniform candidates containing `00`, `FF`, and `A5`; same
  code/operation issues at distinct indexes; defensive snapshots; invalid
  indexes; and JSON field shape/omission.
- Bootstrap headless inspection tests cover real standard compiled uniform
  warnings and verify evidence identifies only the declared range and one
  repeated byte.
- UI `IssueCardProjectionTests` owns defensive JSON read/legacy fallback
  coverage for the report projection.

## Amendment 2026-12-10: optional allowed lengths

- `InputDiagnosticEvidence` may carry `AllowedLengths`, the closed set of the
  exact input lengths the compiler accepts for the address space on the
  selected CtrlRAM route (IC, IC Count selection and branch). It does not
  cover the same address space on another route. It is optional. The set is
  complete for that route or absent: null means no closed set applies or the
  compiler cannot state a complete one.
- Validation: the set is nonempty, every length is positive, and lengths are
  unique. Evidence stores them ascending and compares them by sequence. A set
  requires an actual length and never counts as the only fact.
- JSON omits the field when null, so existing reports keep their shape.
- The set comes from the compiler-declared template capacities that the
  CtrlRAM Replace reference-length refusal already names in its message. The
  refusal carries the set and its exact issue instance only when the set is
  complete: the route accepts no reference longer than its largest template,
  the set is nonempty, no capacity is declared twice, and the set does not
  contain the refused length. Both hosts decide the first condition with the
  same template selection that accepts a longer reference.
- A route with a reference envelope also accepts references longer than its
  largest template, for example NT51950 and NT51951. Its refusal carries no
  set, and its message is unchanged.
- The Infrastructure CtrlRAM authoring adapter attaches the set only to the
  exact issue instance the refusal carries. It never parses the message or
  matches by code or operation (decision 2).
- The set appears only in the CtrlRAM inspection result's
  `AuthoringCompilationFindings`. `CompositionRunReport.InputDiagnostics`
  never carries it, because the reference-length refusal happens before
  compilation.
- Translating bank-local evidence to complete-file coordinates drops the set,
  because bank-local lengths would contradict the complete-file actual length.
- Presentation may display the set and must not derive it.
- Verification: Infrastructure `CtrlRamReferenceLengthRefusalTests` cover each
  completeness condition. Bootstrap inspection tests show NT51950 single at
  0x37001 without a set and NT51929 single at 0x40001 with `[0x40000]`. The
  CtrlRAM route comparison keeps both hosts' evidence equal.
