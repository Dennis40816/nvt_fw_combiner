# BUG-20261203-managed-install-identity-conflict-flake: a first managed install returned IdentityConflict once on CI

Status: open; cause not proven
Severity: P3 (test flake; no product failure is known)
Found: 2026-12-03, Claude Code NFC UI session (Claude Sonnet 5.5), from pull request 806 run `46968097414` at
`38bf2c1ee` (message center screens; its diff changes no version-management file). Job `dotnet / test (core)`
(`143774680710`): the test failed on attempt 1 and passed on the in-job retry, so the decision 193 gate marked it
flaky and `dotnet / build-test` (`143790781042`) failed with "flaky test has no bug record".
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.FileSystemManagedVersionRepositoryTests.InstallPromotesClosedPayloadAndInventoryDetectsTamper`,
`tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemManagedVersionRepositoryTests.cs` line 34.
Observed: the first `InstallAsync` into an empty managed root returned `IdentityConflict`. 2534 of 2535
Infrastructure tests passed on attempt 1. The failed test took 40 ms. The retry passed.
Expected: the install succeeds.
Evidence: `evidence/1.3.0/flake-46968097414/` (test-area relative): the attempt-1 and attempt-2 result files and the
shard manifest. The `digest-mismatch: error` line in the aggregate job log is only an input of the artifact download
step. It is not this failure.
History: the same test returned `IdentityConflict` once in a local full run at `022219d53` (1.1.10,
`docs/governance/change-records/VERIFY-1110-DOTNET-RESOURCE-SCHEDULING-01.json`). The cause was never reproduced
(ADR 0079).
Investigation (source at `66a9534e9`):
- A fresh install can return `IdentityConflict` from four places in
  `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemManagedVersionRepository.Installation.cs`:
  the promotion rename (only for `Changed`), the custody capture of the promoted tree (every custody issue), the
  re-read of the admission record, and the final verification (any read error counts as damage) or the topology
  recheck.
- The failed install could remove what it had written, by cleanup or rollback: a failure of either reports
  `CleanupIncomplete` instead. The in-job retry is a new run in a new workspace and passed. Neither fact names the
  failing step.
- Ruled out: another test of the same process running at the same time. The class is in the serial
  `ReadyProbeProcessSerialGroup` collection, and no other Infrastructure result overlaps the failed test.
- Most likely, not proven: the custody capture of the just-promoted tree. It opens each new file with `ShareRead`
  only. A handle that another process holds with write or delete access then gives `Contended`, and the install
  reports `IdentityConflict` without that detail.
- Not reproduced on the development PC, with temporary trace lines at each of these places:
  repeated installs into a new root for 6 minutes, and 8 passes of the application process test class with this test
  class (172 tests per pass). Nothing failed.
- The install result keeps neither the failing step nor the custody issue, so the CI evidence cannot name the path.
Related: `BUG-20261001-stable-launcher-handoff-start-flake` has a similar most likely cause, also not proven: custody
of a freshly copied file, in the same serial group, with a result that drops the custody issue. This record does not
claim the same cause.
Recurrence 2026-12-19 (pull request 1095, run `50350490689`, head `9d4aaedc5`, job `155337947404`, shard `core`): a
second test returned `IdentityConflict` from its first `InstallAsync` into an empty managed root:
`NvtFwCombiner.Infrastructure.Tests.VersionManagement.FileSystemManagedVersionRepositoryTests.RepositoryLeaseRequiresApplicationRoleForExecutable`
(theory case `role: "reference", expected: Tampered`, the third case of the theory; `FileSystemManagedVersionRepositoryTests.LaunchLease.cs`
line 154). The test failed on attempt 1 after 109 ms and passed on the in-job retry. 1,851 other Infrastructure results passed on attempt 1.
The pull request moves Bootstrap supervision to Nvt.Core and does not change the install path or this test's setup. The
install itself already ran through Nvt.Core's `FileSystemManagedVersionRepository` (pull request 1091, merge `be92127cf`). The
fresh install can return `IdentityConflict` from the same four places this record describes, now in Core's `Installation.cs`. The Core
result keeps a `FailureDetail` string for each of those places (`promotion-rename:`, `promoted-capture:`,
`admission-comparison`, `installed-verification:`, `topology-recheck`), but the test message printed only the issue, so the
CI evidence cannot name the step. Evidence: `evidence/1.3.0/flake-50350490689/` (test-area relative): the Infrastructure
attempt-1 and attempt-2 result files. Not reproduced on the development PC: 40 sequential runs of the three theory cases
passed. This record does not claim the same cause as the first occurrence.

Next step: print the failing step. The install-success assertions in `FileSystemManagedVersionRepositoryTests.cs` and
`FileSystemManagedVersionRepositoryTests.LaunchLease.cs` now print `Issue` and `FailureDetail` together. Decide about a
bounded retry only after an occurrence names the step. Do not retry or relax the test before that.
Owner: NFC UI session until the investigation names a fix owner.
