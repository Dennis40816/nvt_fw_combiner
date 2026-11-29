# BUG-20260930-managed-start-deadline-residual-windows: four microsecond-scale, fail-closed windows in the managed start deadline

Status: N1-N3 fixed on `feature/1.3.0/managed-start-windows`, merge pending. N4 open (the ten-second port contract)
Severity: P3
Found: 2026-09-30, independent Claude Opus 5.5 R3 delta review of
`feature/1.1.15/flaky-fixes`@`95e2c1747`
Where: `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/ManagedStartDeadline.cs:23-62`, `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/BootstrapStartupProtocol.cs:238-272`,
`src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedApplicationProcess.cs:94,229-230`, `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/AnonymousPipeManagedLauncherProcess.cs:140,206-208,299-300`
Observed: none reproduced; each window is found by reading the code.
- N1: `BootstrapAdmissionSignal.ReportAdmittedAsync` (`BootstrapStartupProtocol.cs:238`) does not catch cancellation. If
  the deadline fires after its entry check and before the flush completes, the reported state stays at the in-flight
  value `-1` (set at `:248`), so no later report can succeed. The candidate and the
  last-known-good fallback share one process object, so the fallback's admission report returns false and the
  result is `StartFailed`, not a rollback.
- N2: both adapters check the deadline before they check whether the lifetime lease was acquired. If the deadline
  expires exactly while the lease is busy (an old tree still alive), the result is `ReadyTimeout` instead of
  `TerminationUnconfirmed`, and the coordinator writes a rollback phase.
- N3: caller cancellation before process creation rethrows without waiting for the worker to release the lifetime
  lease, so an immediate retry in the same process can see `TerminationUnconfirmed`. Creation is refused, so no
  late process appears.
- N4: after creation, cleanup is two five-second waits plus overhead against a ten-second bound, so a cleanup that
  finishes near the bound can report a false `TerminationUnconfirmed`.
Expected: each path settles on the outcome ADR 0056 and `docs/contracts/launcher-bootstrap-v1.md` name for its
actual state, or the window is recorded as accepted with its reason.
Evidence: the code lines under Where; the independent review of `95e2c1747` is recorded in
`docs/handoff/1.1.15/WS-FLAKES.md`. Every case fails closed and none can start a late process.
Owner: Codex, `feature/1.3.0/managed-start-windows`. Decision 218 (owner, 2026-10-01,
[1.2.x board](../1.2.x.md)) requested these fixes with C01-2 and R05-02 (item R51).
Resolution (2026-11-29): N1-N3 fixed, merge pending. The line numbers under Where refer to `95e2c1747`.

- N1: check cancellation before claiming the receipt, then finish the single nine-byte write without
  cancellation. Reuse a completed receipt for LKG without writing again. Windows .NET 10 routes this
  synchronous anonymous pipe's `WriteAsync` through `AsyncOverSyncWithIoCancellation`, which can call
  `CancelSynchronousIo`; cancellation supplies no committed-byte count, so retry must not assume zero bytes.
  `PipeStream.FlushAsync` is a no-op and does not itself honor cancellation. The parent reader returns the
  prefix at EOF and accepts only exact `ADMITTED`: an incomplete prefix is rejected, while `ADMITTED`
  without a newline is accepted. IO failure remains terminal, and the adapter's post-report deadline
  check still requires confirmed cleanup before fallback. No cancelled READY is accepted.
- N2: both adapters classify a failed lifetime acquisition as `TerminationUnconfirmed` before checking
  deadline expiry; final validation and process creation remain behind the unchanged cancellation gate.
- N3: caller cancellation before creation waits for worker completion with the existing cleanup bound,
  then rethrows cancellation, whether the worker cancels or returns a result. Expired cleanup is also
  bounded; the worker retains its cancelled creation gate and cannot create a late child. A caller
  cancellation also wins over a busy-lease result, because no child exists at that point.
- N4: left unchanged, because the fix needs a cleanup budget decision. With the present waits the bound is
  `(2 * ManagedProcessTermination.DefaultWaitTimeout) + CleanupOverheadAllowance`, where the named
  allowance must be positive for disposal/scheduling. Both waits currently permit five seconds, but
  `IManagedApplicationProcess` (`ManagedActivationCoordinator.cs:48`) and `IManagedLauncherProcess`
  (`LauncherBootstrapContracts.cs:392`) cap terminal cleanup extension at ten seconds. A positive
  allowance exceeds that contract. A shared budget, parallel confirmation or a shorter inner wait keeps the
  contract but changes cleanup behavior.
  The ten-second bound therefore remains, returning `TerminationUnconfirmed` without fallback if the
  worker is still unfinished. An owner decision selects one of these.

Evidence added: deterministic receipt-entry/write/flush cases, busy-lease expiry in both adapters,
pre-creation cancellation with lease release and bounded late-creation refusal, and manual-clock
characterization of N4 at both wait limits plus confirmed cleanup before the limit. Original tests remain.
Runtime reference: .NET `v10.0.0` sources `PipeStream.Windows.cs:181-203`, `PipeStream.cs:124-142`,
`AnonymousPipeClientStream.cs:63-70`, and `Common/src/System/Threading/AsyncOverSyncWithIoCancellation.cs`
in the public `dotnet/runtime` repository.
