# BUG-20261212-launcher-local-observation: Healthy entry can exit 13 under load

Status: fixed
Severity: P1
Found: 2026-12-12, owner-supplied package comparison, reviewed by Codex (GPT-6) on feature/1.3.0/launcher-load-independent-startup@7192d50792b1047e2aa0c980e06c2a6c77003fd4
Where: ManagedLauncherEntry.cs, ManagedLauncherEntryCoordinator.RunAsync
Observed: Local observation returned HealthUnavailable at the 250 ms progress threshold.
Expected: A slow read shows progress and can still launch, per ADR 0094.
Evidence: The same package exited 13 in 10 of 10 runs with half the cores busy.
Owner: Codex, feature/1.3.0/launcher-load-independent-startup
Resolution: Local patch starts the admission clock after observation. SlowHealthObservationShowsProgressAndStillLaunches and InFlightCallerCancellationIsNotConvertedIntoHealthFailure passed. Packaged comparison pending.
