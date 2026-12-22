# BUG-20261221-n131-local-state-read: local-state read failures are silent

Status: fixed locally (uncommitted)
Severity: P2
Found: 2026-12-21, Codex primary agent, during N-131 at `feature/1.3.0/n131-local-read`@`04e4ae734c9ab4148a4cfbb6254fa9345d7e44d3`
Where: `ShellPreferenceFileStore.LoadAsync`, `ReportHistoryFileStore.LoadAsync`
Observed: caught read/JSON failures return defaults or empty history without an outcome for the shell.
Expected: L09/L10 use the existing local-state notice and localized read-failure text, including the file path; missing files stay silent.
Evidence: both load catch blocks discard the exception; `GetLocalStateReadFailure` has no production caller.
Owner: Codex primary agent, current local task branch
Resolution: both load returns retain a `ReadFailed` field, distinguishing `LocalFileNotFoundException` from read/JSON failures. Preference startup carries it into the existing notice; history restore and its later optional-stage attempts do likewise. Read notices reuse the existing three-line resources, path detail and language publication, and offer no save Retry. The strip has no dismiss action. A later successful save clears that target's notice.

Admission: R1, local-state Presentation behavior only. Extend the two existing load returns with a `ReadFailed` field; reuse the file adapter's `LocalFileNotFoundException`, default snapshots, startup pipeline, save coordinators, localized text and notice. No persistence interface, format, write implementation, firmware bytes, ranges, order, integrity or support behavior changes.
Searched: `ShellPreferenceFileStore.LoadAsync`, `ReportHistoryFileStore.LoadAsync`, `LocalFileReadException`, `GetLocalStateReadFailure`, `LocalStateSaveNoticeViewModel`, `concept-owners.md`; the two loaders own fallback and the existing notice owns visibility, retry and language publication.
Owned paths: the two loaders, preference startup wiring, existing notice, affected load consumers in UiSmoke tests, and this required bug record. Narrow gate: local-state notice and affected preference/history load tests in Release, through an acquired heavy-work slot before the owner's deadline. Final integration/full-suite/review gates remain with the caller.
Concept copies added: 0. Concept copies removed: 0.

## Local verification and scoped review

Source: uncommitted patch over the head named above. Primary-agent scoped review checked both load pipelines, typed missing-file discrimination, existing fallback values, target-specific recovery, mixed read/save notices, localization, detachment, and the unchanged XAML/control surface. Both stores' complete `SaveAsync` implementations and persistence schemas remain byte-for-byte equal to HEAD. No firmware behavior is affected. This is a local correctness review, not an independent committed-head/PR review.

Reviewed source/test patch identity: SHA-256 `b580a06b29d879164b77d1f86e8f18b70477150f0ffa040e90efd6f4c6ecf04f` of `git diff --binary -- src tests`.

The first behavioral run passed 90/92 and exposed an ordinary startup race: history restore republishes its fallback, causing the existing automatic save to erase the corrupt-file notice or replace an unreadable-file notice with a save Retry. The fix presents the read outcome after that restore-triggered save and its posted notification settle. Later saves use the existing success handling. The failing TRX is retained as `n131-third.trx` in the test area's `n131-local-read` directory.

Final commands, with user-level test-area/TEMP/TMP/TMPDIR setup and an acquired narrow heavy-work slot:

- `dotnet build tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj -c Release --no-restore --nologo -v minimal -m:6 -p:UseSharedCompilation=false`: PASS, 0 warnings, 0 errors.
- `dotnet test tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj -c Release --no-build --no-restore --nologo --filter 'FullyQualifiedName~LocalStateSaveNoticeTests|FullyQualifiedName~DesktopStartupUsesOneOverlappedPreferenceSnapshot|FullyQualifiedName~ShellPreferenceFileStoreRoundTripsAndInvalidValuesFallBack|FullyQualifiedName~ReportHistoryPersistenceTests|FullyQualifiedName~ReportHistoryControlTests'`: 92 passed, 0 failed, 0 skipped; `n131-fourth.trx`, 57 seconds.
- Eight new file-read cases cover missing, readable, corrupt and exclusively locked files for both targets, path-bearing notice content, hidden/disabled save Retry, and successful-save recovery. The existing bilingual read-copy test now exercises notice rendering and language changes; mixed-target recovery is covered separately.
- `git diff --check`: PASS. Production nonblank lines: 89 added, 37 removed, net +52.

The final workload released its slot at 20:38 local time, before the 20:55 cutoff. Full UiSmoke/Application/Architecture suites and independent integration review remain with the caller. No commit, push, GitHub write, layout/style/resource edit, Settings edit or Message Center edit was performed.
