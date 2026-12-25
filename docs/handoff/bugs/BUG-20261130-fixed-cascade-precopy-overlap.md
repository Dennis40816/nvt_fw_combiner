# BUG-20261130-fixed-cascade-precopy-overlap: Fixed cascade staging cannot lower as independent pre-copies

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, while inspecting the fixed NT51926 cascade comparison gap on `feature/1.3.0/rx-general` based on `bba9b214cca4c7e50f746fa61032e82d0221cdbd`.
Where: `IcRuleCompiler.Processors.cs`, `AppendProcessor`; fixed source `nt51926-ctrlram-replace-fw141-cascade`.
Observed: Imported invocation pre-copies lower to five independent operations. Its processor inherits the existing fixed profile's `Reject` overlap. Domain then rejects the processor writing the same CtrlRAM ranges. The existing fixed profile keeps source staging inside its one processor operation and has no preceding operations to overlap.
Expected: A fixed-source comparison must use the exact fixed profile and the same typed inputs, then explicitly report any unsupported staging contract; it must not invent user mappings or relax overlap.
Evidence: Static trace through `AppendProcessor` and `CompositionPlan.ValidateOperationOverlap`. The repaired fixture pins `InvalidCompilation` / `overlaps earlier operation` for both TP-work and full-flash. No dotnet or firmware execution was authorized; host reproduction is required.
Owner: nfc-last6, feature/1.3.0/last6.
Resolution: The owner authorized restoring the exact product contract. The local patch declares five staged sources inside the invocation, lowers them to ExternalProcessorInvocation.StagedSourceBindings, and explicitly preserves the product stage's Reject policy. No independent pre-copy operations or named staged artifacts remain. Added both-view equality, missing-staging, changed-overlap and cross-stage overlap tests. Host build, execution and review remain pending; no fixed-binding Golden certification is claimed. Closed 2026-12-24: the affected fixed source `nt51926-ctrlram-replace-fw141-cascade` was removed from the profiles on 2026-11-30 (`7c922bd7c`), and `StagedSourceBindings` itself is now removed because nothing else declared it.
