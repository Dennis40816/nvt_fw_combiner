# ADR 0094: Launcher startup waits

- Status: Accepted
- Owner decision: 2026-12-12
- Amends: [ADR 0062](0062-first-run-managed-setup.md#bounded-startup-admission)
  for local observation, writer waits and startup supervision, and
  [ADR 0051](0051-managed-version-installation-and-activation.md) for the
  managed child's writer wait after READY.

Cold launches and writer contention can outlast performance targets. Show
`Checking installation...` at 250 ms if observation is pending. Wait for
the result or user cancellation. P95 targets remain release evidence.

Bootstrap releases the state writer before waiting for a child. The managed
child's reload after READY and Setup's initial writer acquisition wait for
release or lifetime cancellation.

Use one 60-second anti-hang guard, defined by
`ManagedLauncherEntryCoordinator.StartupHangGuard`. Admission starts after
healthy observation or after Setup records the launch, includes Bootstrap
custody and start, and ends at `ADMITTED`. Completion then starts a fresh
guard. Both Launcher and Desktop use the same duration for each READY
attempt. A rollback after a confirmed failure shares the remaining outer
completion time. No attempt extends the outer guard.

The stable restart handoff starts Bootstrap without an outer supervisor.
Bootstrap and the version Launcher use the guard for each writer wait.
If Bootstrap cannot reacquire the writer after a child attempt before the
guard expires, it returns `StateUnavailable` and retains the recovery record.

After first-install READY, Setup uses one fresh guard across writer
reacquisition, durable state validation and exact marker removal. If it
expires, return `RecoveryRequired` and retain the transaction
for recovery. The explicit recovery action keeps its separate writer policy.

Keep the 500 ms cleanup observation outside the operation guard. It can
only confirm termination after failure or cancellation. Unconfirmed cleanup
still returns `TerminationUnconfirmed`. Only an accepted result releases the
child tree.
