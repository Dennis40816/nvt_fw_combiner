# BUG-20261212-bootstrap-startup-writer: App initialization can interrupt Bootstrap commit

Status: fixed
Severity: P1
Found: 2026-12-12, owner-supplied startup diagnosis, reviewed by Codex (GPT-6) on feature/1.3.0/launcher-load-independent-startup@7192d50792b1047e2aa0c980e06c2a6c77003fd4
Where: LauncherBootstrapCoordinator.cs, StartupWriterLeaseTimeout
Observed: After READY, a writer still held at 250 ms caused StateUnavailable and Bootstrap exit 18.
Expected: Wait for writer release or lifetime cancellation per ADR 0094.
Evidence: The original startup timeout applied to both selection and READY commit.
Owner: Codex, feature/1.3.0/launcher-load-independent-startup
Resolution: Local patch uses the cancellable infinite wait. StartupWaitsForWriterReleaseAndCommitsReady passed for both acquisitions. StartupWriterAcquiresFileAfterCurrentWriterReleasesIt passed with a real file. Packaged comparison pending.

At `ba5036a9`, direct restart had no outer supervisor to cancel that wait.
The 05c patch uses the shared startup guard. In the manual-clock tests,
release at 59 seconds allowed READY and expiry at 60 seconds returned
`StateUnavailable` with `CandidateLaunchRecorded` intact.
