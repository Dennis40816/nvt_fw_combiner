# BUG-20270102-core-button-diagnostic-badge: Diagnostic badge caption inherits an unreadable action color

Status: fixed
Severity: P2
Found: 2027-01-02, Codex primary agent (GPT-6), while resolving UiSmoke after the Core role migration, at feature/1.3.x/c3-core-buttons@885427eb3
Where: src/NvtFwCombiner.Presentation.Avalonia/MainWindow.axaml
Observed: ActiveBadgeCount changed from white to the containing action foreground while retaining a danger-red badge background.
Expected: Diagnostic count remains readable on its semantic danger badge.
Evidence: Pre-migration/current badge XAML; there is no rendered badge-color regression among the supplied failing methods.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local uncommitted correction only. Restore its contrasting caption with Nvt.Button.PrimaryLabelBrush; leave the semantic red badge background intact. Build/test execution and before/after owner screen review are pending under the owner's explicit no-execution restriction; no verified fix is claimed.
Confirmed 2027-01-02 (Claude): DiagnosticBadgeCountKeepsItsOwnColour asserts the local colour on the count. No screenshot shows the badge.
