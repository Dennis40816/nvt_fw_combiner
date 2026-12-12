# ADR 0097: Return pre-run refusals as results

- Status: Proposed
- Date: 2026-12-12
- Scope: 1.3.0 development line, item 74 V3, R2 Application and adapter contracts
- Amends: [ADR 0072, decision 68](0072-event-buffer-format-configuration.md#2026-09-26-amendment-execution-admission-refusal-decision-68), refusal transport only, subject to acceptance

## Decision

Application would return a `CompositionRefusal` wherever it currently raises
`CompositionPreRunRefusalException`. The change would migrate every caller and
delete that exception in the same pull request. Profiles would keep IC binding
unwinding private and return `IcFileResult<T>` to Infrastructure, which would
neither throw nor catch `IcBindingException`. The existing owners would still
decide when and why to refuse. ADR 0072's admission order, the captured inputs
and processor, issue identity and ordering, messages, CLI exits, UI state and
publication guarantees would all stand. ADR 0072 remains in force while this
proposal is under review.

## Application results

A completed run, including a failed run, requires a real report. A refusal has
no report, output bytes or commit receipt. Use one Application base
`CompositionRunOutcome` with a `private protected` constructor and two sealed
cases, the existing `CompositionRunResult` and `CompositionRefusal`. The latter
defensively copies a nonempty list of the original `CompositionIssue` instances
in order. Preserve each code, message, operation ID, severity and associated
evidence. Its `Message` joins each `{Code}: {Message}` with `" | "`.
Making the report optional would weaken every completed-run consumer.

Use existing results where they carry the required information. In the tables,
`R` denotes `CompositionRefusal`. A check returning `R?` passes on null.
A named tuple with a refusal returns either its payload or the refusal.
These are method signatures, with no generic result library.

| Producer | Proposed return and first failure |
| --- | --- |
| `AbMergeAuthoringExperience.CompileIntermediateCapability` | `(ResolvedCapability? Capability, CompiledOutputNamingRequirement? Naming, R? Refusal)`. Check publication, required DP and naming in that order. Forward compiler issues or use the existing compilation failure. Explicit Dummy succeeds with all three null. |
| `ResolveTpFirmwareFileName` and the Bootstrap delegate | `(string? FileName, R? Refusal)`. A workflow without an intermediate succeeds without a name. |
| `CompositionOutputNamingExperience.ResolveAcceptedOutput` and `PrepareAutomaticOutputAsync` | Keep `CompositionOutputPreparation` and its async form, adding an init-only `R? Refusal`. Retain the primary display name. Stop a refused proposal before creating an intent or changing the UI naming snapshot. |
| `CaptureFormatAsync` | Reuse the assessor's `ValueTask<(AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues)>`. A null selection with no issues succeeds. Stop on issues before invoking the proposal factory. |
| `ResolveAcceptedBundleProposal`, its factory, both `PrepareBundleProposalAsync` overloads, their core and `PrepareConfirmationAsync` | Return `(CompositionOutputBundleProposal? Proposal, R? Refusal)` synchronously or in `ValueTask`. Preserve the accepted session, authoring identity and exact naming-issue checks. Publish confirmation only on success. |
| `CompositionExecutionExperience.ExecuteAbMergeAsync` | Return the format issues as a refusal through `ValueTask<CompositionRunOutcome>` before processor or destination work. An AB reload still produces `AB_FORMAT_SESSION_STALE` before catalog admission. |
| `RunCompiledCompositionAsync` selected-file check | Remove `VerifySelectedFilesAsync`. Await the existing `CheckSelectedFilesAsync` returning `ValueTask<ImmutableArray<CompositionIssue>>`. Standard, AB and CtrlRAM Build refuse on any issue. General Merge retains `warnChanges: true`, one identity read per path, per-row warnings and accepted bytes. Preview does no path check. |
| `AcceptedSessionExecutionInputs.Create` and `AcceptedSessionCompositionExecution.Admit` | `(AcceptedSessionExecutionInputs? Inputs, R? Refusal)`. Reject broken request, readiness, capability and accepted-byte invariants as before. Check catalog currency before lease validity. |
| `AdmitProcessorLease` and `CreateStaleRefusal` | Return `(IExternalProcessor? Processor, R? Refusal)` and `R` respectively. Catalog reload, changed generation, missing runtime and invalidated generation retain their distinct reasons, `capability.readiness.runtime-snapshot-stale` and workflow ID. |
| `AbDummyIntermediatePreparation.PrepareAsync` | `ValueTask<(CompositionOutputBundleCommitArtifact? Artifact, DateTimeOffset? NamingInstant, R? Refusal)>`. On failure put `ab-merge.intermediate.execution-failed` first, then only the preview report errors. Stop before preparing the destination. |
| `CompositionIntermediatePublication.RefuseEqualNames` and `CommitAsync` | Return `R?` for a path collision before execution. Commit returns the writer tuple below, or a refusal with `output.artifact-writer-unavailable` when the required bundle writer is missing. |

Acquire the processor lease immediately before the single admission with no
intervening await. Use the admitted bytes, compilation and processor throughout.
A reload after admission affects only the next run. Keep the readiness and
evidence boundaries of [ADR 0048](0048-headless-slot-readiness-and-compilation-identity.md),
[ADR 0069](0069-input-diagnostic-evidence.md) and
[ADR 0093](0093-source-size-shared-evaluation-and-retirement.md).

Propagate `ValueTask<CompositionRunOutcome>` through `CompositionRunService`
(`RunAsync`, `RunWithProgressAsync`, `PreviewOrBuildAsync`, `BuildAsync`),
accepted execution, all surviving workflow routes, their request delegates,
the execution port and `CompositionRunWork`. Complete progress in `finally`.
Direct service `PreviewAsync` can retain `ValueTask<CompositionRunResult>`
because all service refusals require commit. Accepted Preview can still refuse
before entering the service. Preserve completed processor failures and the
existing delivery-failure report after a committed primary.

## Destinations and publication

| Producer | Proposed return and responsibility |
| --- | --- |
| `ProtectedCompositionDestinationProvider.Prepare` | Keep `CompositionExecutionDestination` with an init-only `R? Refusal` and no writers on refusal. Check it before execution. `EnsurePrimaryDoesNotAlias` and `EnsureIntermediateDestination` return `R?` with `output.destination-refused` and `ab-merge.intermediate.destination-refused` respectively. |
| `EnsurePrimaryOutputPath` and `ICompositionOutputCommitPreflight.EnsureCanCommit` | Return `(string? Path, R? Refusal)` and `R?` respectively. Preserve live alias checks at preflight and commit, including single-file commits. |
| `ICompositionOutputWriter.CommitAsync` and `ICompositionOutputBundleWriter.CommitBundleAsync` | `ValueTask<(CompositionOutputCommitReceipt? Receipt, R? Refusal)>`. Forward both outcomes through protected writers. Validate receipts only on success. Concrete single-file writes still throw ordinary I/O errors. The editor and delivery writer unwrap the successful receipt. |
| `AtomicBundleCompositionOutputWriter` | `ValidateArtifactPath` and `ValidateChildPaths` return `R?`, including on promotion retry. `WriteAdditionalArtifactAsync` returns `ValueTask<R?>`. Preserve the intermediate destination and commit refusals. Clean staging on refused and exceptional exits, retaining cleanup data on faults. Never remove a promoted directory. |
| `AtomicFileCompositionOutputWriter` | `EnsurePairIntermediateDestinations` and `EnsurePublishedIntermediatesDoNotAliasPrimary` return `R?`. Return a destination refusal before staging or a path collision after compensation. `CreateIntermediateRefusal` returns `R` with the existing reason, exception type and message. The existing intermediate I/O, access and argument filter yields `ab-merge.intermediate.commit-failed`. Rethrow other faults after successful cleanup. |

Keep [ADR 0050](0050-atomic-output-bundle-delivery.md) and the
[1.3.0 delivery contract](../../SPEC.md). Publish a bundle once. For loose
files honor cancellation before promotion, publish the intermediate first and
the primary last, and compensate promoted and staged files on returned
collision as well as thrown failure. Restore overwritten files. If cleanup
fails, put the commit failure first and append each cleanup issue with its
leftover path in order. For a collision preserve the literal diagnostic
`The loose delivery failed (CompositionPreRunRefusalException): {collision.Message}`
even after deleting the exception type.

If the separate RuleRun publication caller survives, check the destination and
commit before success. Use `RuleRunStageResult<CompositionOutputCommitReceipt>.Stop`
and `RuleRunResult.Failed` with the primary issue code and its message as
subject. This covers a previously uncaught path and adds no CLI command.

## Six consumers

All four CLI handlers return `CompositionFailed` (1) on refusal, before normal
printing, output or report writing. Preserve usage 64, existing software-error
70 mappings and propagation of unrelated invariant failures.
`PrintIssuesAsync` writes `Issues:` to stderr, then one line per issue with two
leading spaces, the code, optional ` [operationId]`, and `: {message}`.

| Consumer | Action on refusal |
| --- | --- |
| `CliApplication.RunStandardMergeAsync` | Match the accepted run outcome and call `PrintIssuesAsync`. |
| `MergeCliCommandHandler.RunAsync` | Call `PrintIssuesAsync`. General Merge selected-file warnings stay in the completed result. |
| `ReplaceCliCommandHandler.CompleteReplaceRunAsync` | Propagate the outcome through the CtrlRAM `RunAcceptedAsync` delegate and call `PrintIssuesAsync`. |
| `AbMergeCliCommandHandler.RunAsync` | Fold in `RunCoreAsync`. Check the proposal before choosing delivery and the run before printing. Either refusal writes exactly one stderr line `error: {refusal.Message}`. The second, best-effort automatic name lookup keeps the existing target on refusal and continues to execution. |
| `MergePresentationViewModel.RequestBuildOutputDeliveryAsync` | Discard superseded sessions or preparations for either outcome. For a current refusal publish `Build blocked`, the refusal message, `No output` and false. Refresh AB readiness and leave the dialog closed. |
| `CompositionRunPresentationViewModel.RunCompositionAsync` | Before report projection, apply selected-file changes while publishable. Recheck `CanPublish` after awaiting them. Publish `Build blocked` or `Preview blocked`, the message, `No output` and false, then notify `LastRunResult`. Preserve report, history, ownership, progress drain and completion. Only a report-bearing run sets `completedResult` or supplies drafts and warnings. |

## IC binding boundary

**No Infrastructure `IcBindingException` site represents a programming or I/O
error.** Remove all nine throws (including six through `StaticMissing`), ten
typed catches and both filtered arms. Keep internal Profiles unwinding.
Reuse the binding part of `IcContractProjector` in `IcDocument.Bind<T>` for
throwing primitives. Catch only that exception and return its original
`IcFileError` in `IcFileResult<T>.Failure`. Consume existing failures directly.
Evaluate throwing sequences inside Profiles in order so the first failure,
source mark, subject, related subject and compilation issues survive.

| Producer | Existing result to use |
| --- | --- |
| `ReadBankPublicationBindings` | Consume both `ProjectPhysicalContext` results as `IcFileResult<IcPhysicalMapCompilationContext>`, layout before local. Remove `RequirePublicationContext`. |
| `StaticCompileRequest`, `CreateMapBoundRequest` | `IcFileResult<IcRuleCompileRequest>`. Have `StaticMissing` return the located `IcFileError`. Reuse the static contract once, resolve processors before capture substitution and report the first duplicate capture. |
| `ActiveIntegritySteps`, `ResolveMapBoundProcessors`, `ResolveManifestProcessor` | Use `IcFileResult<T>` with `ImmutableArray<IcStep>`, `ImmutableDictionary<string, IcResolvedProcessor>` and `IcResolvedProcessor` respectively. Preserve first-use order, ordinal deduplication and dangling-reference marks in the map and CtrlRAM finalizer paths. |
| Bank selection, local request, count, conditions, ranges and scalar binding | Return `IcFileResult<T>` with `IcRuleSelection`, `IcRuleCompileRequest`, `long`, `bool`, `IcAddressedRange` and `IcFactValue` respectively. Reuse the selector, compiler, range and binder operations. |

Keep `StaticProjectionFailure` and `DynamicFailure` as the static and dynamic
compilation projections into `BuiltInFirmwareSourceResult<T>.Refused`.
Preserve the route prefix, MissingFact versus ProjectionRejected, bank-local
issues and CompilationRejected. Tool selection and projection retain distinct
refusals. Consume lock rows in order, retaining InvalidLock and the first
mismatched path. Saved Rule edits append the same field diagnostics and
continue. Surviving RuleRun callers retain `rule.declaration.{Code}`, the
existing selection and compilation failures, and visible fields with null
values on binding failure.

Leave invariant and argument guards, overflow, JSON, cancellation, I/O and
access handling in place. In particular keep the bank version argument and
overflow mappings, the CtrlRAM `input.bank-reference.invalid` mapping, lock
read failures and the non-binding arms of the script-field filters.
[ADR 0001](0001-clean-architecture.md) continues to govern dependency direction.

## Evidence and migration

The V0 baseline is PR #947 at `6268f0de9`. Keep its expected values and full
text unchanged. When the transport changes, obtain the refusal from the
returned case wherever a test currently captures the exception.

- `AcceptedExecutionAdmissionTests` pins the stale code, workflow ID, reason,
  zero destination calls and reload timing. `AbMergeFormatRuntimeTests`
  pins AB precedence and the full stale-session message.
- `CliExecutionRefusalTests` pins exit 1 and complete stderr for all four
  handlers, empty stdout, absent output and report, and propagation of untyped
  failures. AB retains `error: AB_FORMAT_SESSION_STALE: Inspect the current AB inputs before continuing.`
- `ShellNavigationSystemTests.OutputPreparationRefusal` pins the invalid
  configuration detail and closed confirmation. `BuildOutcomeTests.SelectedFileChange`
  pins the changed-input detail, cleared slot and retained report and history.
- `IcBuiltInFirmwareSourceRefusalTests`, `IcBuiltInFirmwareToolsRefusalTests`,
  `BuiltInIcTreeSourceRefusalTests`, `SavedRuleStepFileServiceTests` and the
  bank diagnostics and firmware-version cases in `IcRuleRouteComparisonTests`
  pin located errors, codes and rendered messages through the result path.

After acceptance, land four independently buildable pull requests. Each
includes its callers and behavioral tests.

1. Move IC projection and file reading to Profiles results, including tools,
   lock, Saved Rule and surviving RuleRun callers.
2. Convert static and map compilation, processors, manifest resolution and the
   shared CtrlRAM finalizer caller together.
3. Convert bank publication and compilation, contexts, counts, local requests
   and version selection. Confirm Infrastructure has no binding exception references.
4. Convert naming, execution, destinations, writers and all six consumers in
   one change. Update signature checks and delete `CompositionPreRunRefusalException`
   with its last caller. This PR can proceed independently of the three IC PRs.

Require contract review, unchanged V0 behavior, architecture checks and
applicable complete Golden output comparisons at integration. This proposal
changes no firmware rule, output byte, write range, report schema or release status.
