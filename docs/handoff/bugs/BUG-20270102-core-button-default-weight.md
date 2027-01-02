# BUG-20270102-core-button-default-weight: Existing dialogs do not declare a default button

Status: open
Severity: P2
Found: 2027-01-02, Codex primary agent, during the owner-requested Core button migration, at feature/1.3.x/c3-core-buttons@775528a05c6ced6f2c6967e93ba0ddf9bcab7978 (local patch)
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/*Modal.axaml; src/NvtFwCombiner.DistributionLauncher/LauncherWindow.axaml
Observed: No production Button declares IsDefault. Dialog code focuses safe/cancel controls, often left of the accepting action. Core 0.9.20 applies SemiBold automatically only to an IsDefault text role, so migrated dialogs do not acquire a unique bold default.
Expected: The current owner request asks for exactly one bold default (Enter) button in each dialog, while also prohibiting changes to command/keyboard behavior and local overrides of Core button visuals.
Evidence: Source inspection of IsDefault declarations and ModalInitialFocus/focus-entry callers; the production default declarations are absent. The isolated CoreTextAndIconRolesOwnAllInteractionStatesAndDefaultWeight test covers Core's IsDefault weight when executed by the build agent.
Owner: unassigned
Resolution: Open at the appearance-only boundary. No new IsDefault or local FontWeight override was introduced. The owner must define/authorize fixed default routing, or Core must provide an approved visual-only default marker. No reordering is proposed. See ../1.3.0/C3-CORE-BUTTONS.md for affected surfaces and pending validation.
