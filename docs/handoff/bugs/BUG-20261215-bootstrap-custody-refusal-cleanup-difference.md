# BUG-20261215-bootstrap-custody-refusal-cleanup-difference: Bootstrap custody refusal faults NFC background cleanup

Status: suspected
Severity: P2
Found: 2026-12-15, Codex primary session (runtime-selected model), during launcher slice 4 comparison at feature/1.3.0/launcher-s4-process@f019dbf73465480750f1ce4f4033a531532b0464.
Where: src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/StableLauncherHandoff.cs:333 and :776.
Observed: A refused final executable-custody validation makes the start task throw InvalidDataException. CleanupCore does not include this exception in its start-task observation filter, so cleanup faults before TerminateTreeAndConfirmEmpty. The exported pinned Core receipt explicitly includes InvalidDataException in its corresponding filter at C:/Dennis/dev/work/novatek/core-pc-notes/launcher-inv/core/src/Nvt.Core/Launcher/Transport/ImmutableBootstrapProcessLaunch.cs:380 and continues cleanup. Both paths still dispose their resources in finally; the difference is explicit tree-empty confirmation and task completion.
Expected: The bounded cleanup/termination contract of ADR 0056 and ADR 0094 observes a failed start without abandoning the background cleanup task.
Evidence: Static comparison of the start-task throw, cleanup filters and following tree-termination calls. No test or build was run (owner prohibited execution). This can arise when the held tree fails its final validation, a refusal the existing custody gate explicitly supports. Runtime reproduction remains unverified.
Owner: unassigned.
Resolution: Left unchanged under the task's stop-on-behavior-difference instruction. StableLauncherHandoff and its BootstrapStartupProtocol, BoundedUtf8LineReader and ManagedProcessTransport dependencies remain NFC-owned for this patch.
