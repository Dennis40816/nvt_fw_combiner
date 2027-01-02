# BUG-20270102-core-button-architecture-markup: Architecture tests pin retired button markup

Status: fixed
Severity: P2
Found: 2027-01-02, Codex, from the owner's architecture-test report on feature/1.3.x/c3-core-buttons@775528a05c6ced6f2c6967e93ba0ddf9bcab7978 with the uncommitted C3 patch
Where: tests/NvtFwCombiner.Architecture.Tests/PresentationBoundaryTests.ShellSurface.cs and HostInfrastructureBoundaryTests.LauncherBootstrap.cs
Observed: The owner reports two failures because exact Classes attributes no longer match after Core roles were appended. Static inspection also finds later shell assertions pinning retired segment geometry and old breadcrumb classes.
Expected: The tests retain shell/page/Bootstrap boundaries while accepting the approved Core button markup.
Evidence: Current MainWindow.axaml, MainWindowShellPanels.axaml, MainWindowReportPanels.axaml, MainWindowSharedTemplates.axaml, MainWindowStyles.axaml, and LauncherWindow.axaml preserve the controls and routes and use the Core roles.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local test-only corrections update the class expectations, retain breadcrumb ordering, and assert Core ButtonStyles inclusion and the independent navigation selection indicator in place of retired local segment setters. No production source change was needed. Build/test confirmation remains with the build agent, per the owner's explicit execution restriction.
Confirmed 2027-01-02 (Claude): the Architecture tests pass on this branch.
