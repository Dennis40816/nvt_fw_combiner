# ADR 0094: Launcher startup waits

- Status: Accepted
- Owner decision: 2026-12-12
- Amends: [ADR 0062](0062-first-run-managed-setup.md#bounded-startup-admission)
  for local health observation and startup writer contention only.

Cold execution and ordinary App initialization can both exceed 250 ms.
Show `Checking installation...` at that point if observation is pending.
Wait for the observed result or user cancellation. Start the Bootstrap
admission clock only after observation succeeds.

Bootstrap releases the state writer before waiting for a child. It waits
for acquisition or lifetime cancellation when selecting or committing a
Launcher. Contention alone cannot fail startup. Neither wait has a timer
that decides failure. P95 targets, process supervision, READY, cleanup and
Setup mutation rules stay in force.
