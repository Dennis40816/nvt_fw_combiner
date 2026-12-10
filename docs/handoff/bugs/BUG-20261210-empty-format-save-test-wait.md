# BUG-20261210-empty-format-save-test-wait: A no-op configuration save leaves the race test waiting forever

Status: fixed
Severity: P2
Found: 2026-12-10, primary Codex runtime (model not exposed), while validating the retirement patch based on `db1a4792e`.
Where: `tests/NvtFwCombiner.UiSmoke.Tests/ShellNavigationSystemTests.EventBufferFormat.cs`.
Observed: The race test awaited a refresh signal after saving an unchanged empty configuration. Save was unavailable, so no refresh started and the test host reached its inactivity watchdog.
Expected: A test must start the operation it synchronizes with. `SettingsViewModel.CanSaveEventBufferFormat` excludes unchanged valid drafts.
Evidence: `desay3-pin1` completed 178 UI cases successfully and five unsuccessfully before the watchdog aborted the host; the remaining race cases did not complete.
Owner: primary Codex runtime; host reviews the local patch.
Resolution: The local correction uses the existing explicit refresh for an unchanged valid configuration, retains save recovery from invalid configuration, and detects completion without the expected signal. Fixed in `d62489f21`, with fixture completion in `7568c8fef`. `desay4-fix1` completed all 200 UI cases without a hang; `desay4-ui1` passed all 7 delayed-refresh and configuration-repair cases. Presentation is unchanged.
