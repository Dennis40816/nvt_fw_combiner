# BUG-20261130-test-launcher-stand-in-opens-terminal: An Infrastructure test opens a terminal tab on the desktop

Status: fixed on `feature/1.3.0/ui-testwindow`; merge pending
Severity: P3
Found: 2026-11-30, owner saw a Windows Terminal tab with error 0x800700e8 while tests were running
Where: tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/FileSystemManagedVersionRepositoryTests.WriteCustody.cs, CreatePackageForManagedSetup
Observed: `RealBootstrapAcceptsCompleteManagedContextWithoutValidIdentity` starts the real LauncherBootstrap, a GUI process, which starts the packaged version Launcher with `CreateNoWindow = false`. The test packaged a copy of `where.exe`, a console program, so Windows gave it a new visible console that closed at once. The theory has two cases.
Expected: Running this test opens no console window or terminal tab on the desktop. The product starts a GUI Launcher, so the stand-in must be a GUI program too.
Evidence: The path in the terminal error (`managed\versions\1.0.4\launcher`) and its `--state-path` match only this test. Found by reading the code; the old test was not run again to reproduce the tab.
Owner: PC-NFC-UI, `feature/1.3.0/ui-testwindow`
Resolution: Fixed on `feature/1.3.0/ui-testwindow`, merge pending, by marking the copied stand-in as a GUI subsystem program. Product code is unchanged. The host test run is recorded in the pull request.
