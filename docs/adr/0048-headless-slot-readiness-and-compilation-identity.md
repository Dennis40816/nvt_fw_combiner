# ADR 0048: Separate headless slot readiness from inspection health

- Status: Partially superseded by ADR 0099 for General Replace only; otherwise Accepted
- Date: 2026-08-02
- Accepted: 2026-08-02 by the product and architecture owner through the
  owner-approved discussion and GitHub issue #277
- Owners: Product owner + architecture owner; firmware-owner review remains
  required for any accepted-input or byte-semantic change
- Risk: R2 cross-layer Application contract; any firmware-semantic delta is R3
- Builds on: ADR 0015 and ADR 0046
- Partially supersedes: ADR 0040 only for the independent DP-before-TP
  selection decision; exact-reference and metadata-prerequisite semantics remain
- Amends: ADR 0043 and the `0.10.x` maintainability specification

## Context

The shared firmware-slot Presentation pilot can render empty, checking,
verified, warning, and error surfaces. Its generic non-AB inspection path,
however, currently publishes decoded firmware facts without a typed terminal
input-health result. A selected DP Replace input can therefore remain
`Checking` indefinitely. Standard Merge and CtrlRAM Replace have the same gap
when projected through the shared card.

AB Merge already inspects selected artifacts against a compiled input contract
and produces valid, warning, or blocking health. That behavior is exposed by a
route-specific Bootstrap projection, so copying it into each ViewModel would
create several validators and let UI state become firmware authority.

ADR 0046 already separates the reviewed `CapabilityFingerprint` from the exact
per-compilation `CompilationFingerprint`. Per-slot terminal health must bind
that existing identity boundary rather than define a third slot-specific
fingerprint.

## Decision

### Readiness and inspection are independent typed dimensions

Application owns one immutable per-slot result. It carries two independent
dimensions:

1. prerequisite and selection readiness: `NotApplicable`, `PendingInput`,
   `Blocked`, or `Ready`; and
2. selected-artifact inspection health: `Checking`, `Verified`, `Warning`, or
   `Error`.

`PendingInput` means a named prerequisite is not ready. It includes the exact
prerequisite artifact/slot identity, a typed `LoadArtifactFirst` next action,
and `CanSelect = false` for an independent dependent-slot transition.
`Required` is Presentation terminology for an applicable, dependency-ready,
empty required slot; it is not another Application readiness value and its
picker remains enabled.

An atomic headless request may contain both prerequisite and dependent
artifacts. Evaluation is order-independent and resolves the prerequisite graph
from that coherent request. What is forbidden is publishing an independent
dependent selection against an authoring revision whose prerequisite is still
pending.

`Checking` is transient. A currently selected immutable artifact either
publishes `Verified`, `Warning`, or `Error`, or its result is rejected as stale.
Presentation cannot convert file presence, decoded metadata, a prior green
surface, or a successful prior run into terminal health.

`Verified` means only that the selected source is admitted by the current
compiled input contract. `Warning` is a completed, accepted inspection with a
visible non-blocking diagnostic. `Error` is a completed blocking diagnostic.
None of these states claims that POSTBUILD, CRC/Header, final output integrity,
publication, support, or golden evidence is complete.

### Reuse one compiled input inspector

The headless projection reuses `CompiledInputArtifactInspectionService` and
its compiler-owned length/source-view policy:

- `Valid` maps to `Verified`;
- accepted `Warning` maps to `Warning`; and
- `Blocking` maps to `Error`.

No second length, range, truncation, FlashCode, or input-admission validator is
introduced. For Standard Merge, AB Merge, DP Replace, and CtrlRAM Replace,
Build validates and executes the immutable bytes retained by the exact accepted
session; it does not reopen a mutable selected path. The accepted-session
compiler and execution boundary still revalidates every binding, range,
normalization, operation, and action-readiness contract before execution.

**Supersession note (2026-08-23):** the earlier wording in this section said
that fixed-workflow Build reopened its run-bound source. The accepted immutable
session contract in `SPEC.md` and the owner-approved selector architecture
standard supersede that statement. ADR 0044 remains the distinct authority for
General Merge/Replace run-bound path reopening and is not changed here.

**Dated clarification (2026-11-29; decisions 203 and 311):** This clarification
supersedes "it does not reopen a mutable selected path" above for one identity
check at Build start. Before admission,
Standard Merge, AB Merge and CtrlRAM Replace Build read each selected path again
only to check its identity. Execution still uses the accepted bytes. The dated
clarification in `SPEC.md` defines the check.

### Terminal health binds ADR 0046 compilation identity

ADR 0046 remains the sole owner of `CapabilityFingerprint`,
`CompilationFingerprint`, and their versioned chain. This decision only applies
that boundary to per-slot inspection publication.

`ResolutionToken`, `AuthoringRevision`, and `FileStamp` retain their accepted
independent lifetime meanings. A terminal per-slot inspection publication must
match the active resolution token, authoring revision, slot definition,
accepted file length/SHA-256, and `CompilationFingerprint`. The sole exception
is a typed unreadable-source `Error`: it binds the selected slot/path, active
revision, route, capability, and exact compilation while retaining a null
`FileStamp`; it must never fabricate bytes or a content hash. A definition-level
artifact inspection cache may reuse content under an unchanged
`CapabilityFingerprint`, but it cannot publish terminal health until projected
against the current compilation.

Before a prerequisite permits one unique compilation, readiness may bind a
reviewed dynamic route or deterministic reviewed discovery capability, its
resolution token and capability fingerprint, the authoring revision, and a
compiler-owned discovery slot while leaving `CompilationFingerprint` absent.
The discovery capability identifies the reviewed definition and binding only;
its compiled map is not the current compilation. An unreadable prerequisite or
compilation failure publishes typed `Blocked` readiness and `CorrectSelection`,
not `Checking` or terminal inspection health. `Checking` and every terminal
inspection state require a non-null exact `CompilationFingerprint`.

When one current canonical publication temporarily retains several separately
reviewed exact capabilities behind that prerequisite, the catalog also
publishes one immutable `ReviewedDiscoveryTransition`. It binds the same
`ResolutionToken`, workflow/IC/IC Count axes, discovery route and capability,
compiler-owned prerequisite slot, and a closed sorted set of allowed exact
`RouteId` plus `CapabilityFingerprint` members. A lease with a null compilation
may resolve only to a member of that captured set; an already exact lease may
not cross members. A reload, non-member, changed capability, or caller-created
same-axis catalog is stale. This proof is transition authority, not a third
fingerprint, and it does not permit Bootstrap or Presentation to infer members.
It is deleted for a route set when canonical policy publishes the variants as
one reviewed dynamic capability with one stable capability fingerprint.

**Captured Standard source-envelope amendment (2026-09-23):** a trusted
source-envelope declaration can publish a reviewed dynamic route before a DP
BIN is available. A selected path or `FileStamp`, even with length and SHA-256,
does not supply compiler bytes. Its picker remains `PendingInput` with the DP
prerequisite and `LoadArtifactFirst`, and carries no
`CompilationFingerprint`. A host captures the complete DP once, sends those
same immutable bytes and the full selected-slot set through the existing
authoring compiler, then inspects the exact compiled bindings. An independently
retained terminal result could be reused only if selected slot and path,
accepted length and SHA-256, authoring revision, exact compilation fingerprint,
and current publication token all match; B1 conservatively recompiles from
captured bytes instead of taking that retention path. Different content at the
same length and a catalog reload invalidate the old exact result. Unsupported
captured compilation and stale publication fail with typed issues, without a
length-only fallback. This is definition readiness, not execution admission;
firmware/profile and Golden certification remain separate.

Worker generation and authoring revision are different lifetimes. Generation
suppresses or cancels obsolete background work and may advance for a repeated
refresh. Authoring revision advances only when authoring inputs change. The
#182 DP pilot may keep a dedicated Presentation adapter for this distinction;
#208 must replace it with the six canonical `AuthoringSessionState` instances
and delete that adapter rather than preserve a second session owner.

### Workflow application

- **DP Replace:** Reference is inspected before dependent DP/Initial Code/LDC
  selection. Until then dependent slots are `PendingInput` with selection
  disabled. Reference resolution determines the exact map variant and
  applicability; NT51928 `0x40000` still makes LDC `NotApplicable`, while
  `0x80000` makes it selectable under the declared selection group.
- **Standard Merge:** required Initial Code/DP/TP/LDC section inputs use the
  compiled source-view contract and publish terminal typed health. Profile-
  declared non-uniform plausibility remains warning-only.
- **AB Merge:** the existing route-specific valid/warning/blocking projection
  migrates to the shared Application result without changing complete DP AB
  admission, TPA/TPB placement, topology, bytes, names, or reports.
- **NT51950/NT51951 dependent DP inspection:** TP FirmwareConfig remains the
  exact metadata prerequisite for topology-dependent DPCMI placement. The
  dependent picker is disabled only from typed readiness; Presentation contains
  no IC-specific TP-first rule.
- **CtrlRAM Replace:** the compiler-owned concrete binding length plus
  `truncate-ctrlram` normalization provides the declared-prefix behavior: a
  source shorter than the binding blocks, while accepted trailing bytes warn
  and are excluded from the immutable execution snapshot. Input health remains
  independent from POSTBUILD/runtime dependency readiness.

General Merge/Replace retain their accepted content-authoritative snapshot and
mapping contracts. They may later render through the same Presentation anatomy,
but issue #277 does not redefine their authoring semantics.

### Layer ownership and UI boundary

- Domain and Profiles own prerequisite graphs, map/selection-group semantics,
  compiled input requirements, and the unique compiled composition.
- Application owns authoring transitions, per-slot readiness/inspection
  projection, stable issues/actions, file identity, and stale-result rejection.
- Infrastructure and Bootstrap may read immutable bytes and wire ports only;
  they do not classify terminal health or retain route-specific validators.
- CLI and Presentation consume the same Application result. UI owns localized
  text, icons, colors, focus, accessibility, and file-picker interaction only.

### Ordered Build blocker availability amendment (2026-09-06)

The existing primary Build blocker remains the canonical admission result, but
Application also exposes its immutable ordered `CapabilityActionAvailability`
for the same check-time decision. `Resolve` delegates to that availability's
`PrimaryBlocker`; UI/CLI must not sort or infer an alternative readiness order.

For a matching current readiness snapshot, Application returns the existing
`Build` availability unchanged. Before runtime refresh, the existing authoring,
execution, input, and stale-runtime candidates remain ordered by their current
priorities. Pre-compilation sessions expose all already-known candidates in the
previous group order: status-blocked, status-pending, lifecycle-error, then
lifecycle-incomplete, each ordinal by subject. A same-slot blocking or pending
status suppresses only that slot's lifecycle fallback; a Ready status does not
suppress an error lifecycle. The session's unique status-identity invariant is
relied on before this coalescing, and orphan status candidates remain visible.
No candidate retains the existing workflow-pending blocker.

This is an additive check-time projection only. It does not add a runtime
check, change primary blocker selection, Build admission, input acceptance,
firmware/profile facts, execution, output bytes, or report creation. The
approved UI count is `Blockers.Count - 1`; Presentation consumes the supplied
list without recomputation.

Issue #182 consumes this result for the DP Replace shared-card pilot. Issue
#208 owns bounded per-route desktop adoption. Neither ticket may reopen the
headless state or fingerprint definitions. #208 also owns deletion of the
temporary DP pilot authoring-revision adapter after all six desktop workflows
publish through their canonical Application sessions.

### Pending inspection classification amendment (2026-11-29)

The existing readiness owner, `CapabilityActionBlocker.PendingKind`, publishes
`InspectionRunning` for an `InputPending` blocker whose retained `InputLifecycle`
is `Checking`; all other input-pending lifecycles retain `RequiredInput`.
`CapabilityChildReadiness` and the blocker retain this optional typed lifecycle
from the session slot or inspection status. A Checking session slot remains
Checking even when an accompanying status has another lifecycle.
Both pre-compilation and exact-capability producers retain this fact, including
the Preview/Build resolution performed after runtime refresh. The snapshot
projector consumes the owner result and keeps readiness precedence over a
transient reason with the same cause. Messages, next actions, issue codes,
severity, blocker order and action availability remain unchanged.

## Alternatives

- Treat a selected file as immediately verified: rejected because file
  presence does not prove compiled range, size, or structural admission.
- Keep `Checking` as a generic terminal state: rejected because it hides
  whether inspection completed and cannot drive deterministic Build admission.
- Add ViewModel-specific validators: rejected because UI would become firmware
  authority and CLI could disagree.
- Keep one fingerprint for both reviewed capability and actual compilation:
  rejected because policy approval and per-run selection have different
  identities and invalidation lifetimes.
- Forbid atomic CLI requests until prerequisite files are submitted in a
  particular order: rejected because request ordering is not a firmware fact;
  only the coherent dependency result matters.

## Consequences

- The shared card can show a real green-check `Verified` state instead of a
  cosmetic or permanently checking state.
- Required-but-empty and prerequisite-pending remain visibly and behaviorally
  distinct.
- Existing AB inspection semantics become reusable rather than duplicated.
- Changing Base, TP, IC Count, map variant, selected slots, mappings, or source
  content cannot leave a stale verified surface or enable Build.
- Current specs, architecture documents, issue bodies, and reciprocal ADR
  lifecycle metadata must use the two fingerprint meanings consistently.

## Verification and evidence

- Application tests cover both state dimensions, `CanSelect`, typed next
  actions, atomic request order independence, and stale publication.
- Standard Merge, AB Merge, DP Replace, and CtrlRAM Replace tests prove each
  selected input reaches a terminal typed health result without Avalonia.
- Existing ADR 0046 fingerprint vectors remain authoritative; focused tests
  prove terminal slot health rejects a different `CompilationFingerprint`.
- Existing route golden bytes, operation traces, source ranges, processor write
  ranges, output names, and reports remain unchanged.
- Architecture tests reject Presentation validation, Bootstrap semantic
  ownership, a duplicate inspector, and workflow-specific replacement services.
- Any accepted-input, firmware-range, byte, or processor-authority difference
  stops the R2 ticket and requires firmware-owner R3 review and evidence.

## Dated clarification (2026-11-30, owner decision 16:27)

General Merge's references above to ADR 0044's reopen/refusal policy are
superseded by that ADR's dated clarification: Build performs one identity-only
check per distinct selected path and emits per-row nonblocking changed or
unavailable warnings while executing accepted bytes. Preview adds no identity
check. General Replace and all other workflows keep their present behavior.
See [the report contract](../contracts/composition-report-v1.md#general-merge-selected-file-warnings-130)
for typed warning fields and transport.
