# BUG-20270102-capture-symlink-tests-need-privilege: Three capture tests fail without the Windows symbolic link privilege

Status: open
Severity: P3
Found: 2027-01-02, Claude Sonnet 5.6, running the UiSmoke project at fix/1.3.x/close-during-export@f713bc10af31
Where: tests/NvtFwCombiner.UiSmoke.Tests/DesktopCaptureTests.DestinationAliases.cs
Observed: BrokenSymbolicDestinationExits64BeforeHostConstructionWithoutWrites and both cases of SymbolicDestinationParentExits64BeforeHostConstruction throw IOException from File.CreateSymbolicLink on a Windows machine without Developer Mode (3755 tests, 3752 passed, 3 failed).
Expected: The tests skip with a stated reason, or the contributor setup lists Developer Mode as a prerequisite. No such prerequisite is documented today, per CONTRIBUTING.md.
Evidence: `dotnet test tests/NvtFwCombiner.UiSmoke.Tests -c Release` on 2027-01-02.
Owner: unassigned
Resolution:
