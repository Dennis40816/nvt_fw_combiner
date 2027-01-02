# BUG-20270102-core-button-test-compilation: Core button smoke tests do not compile

Status: fixed
Severity: P2
Found: 2027-01-02, Codex, from the owner's compiler report on feature/1.3.x/c3-core-buttons@775528a05c6ced6f2c6967e93ba0ddf9bcab7978 with the uncommitted C3 patch
Where: tests/NvtFwCombiner.UiSmoke.Tests/ShellBarBackButtonStateTests.cs and XamlControlStyleContractTests partial files
Observed: The owner reports 37 compiler/analyzer diagnostics, including incompatible Color/BoxShadows operands, invalid FontWeight.Weight members, a static lambda capture, and style/analyzer violations.
Expected: The smoke project compiles with all existing assertions and analyzer rules enabled.
Evidence: Owner-supplied diagnostics; Avalonia 12.1.1 package API documentation identifies FontWeight as an enum and BoxShadow.Color as a Color. See the line-by-line correction checklist in ../1.3.0/C3-CORE-BUTTONS.md.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local test-only corrections are applied. The ring assertion now checks an attached focus adorner's border colour and retains the rendered-pixel minimum. Build/test confirmation belongs to the build agent; the owner explicitly prohibited execution in this session. No tests, thresholds, analyzer rules, or reviewer-added slot-colour coverage were removed or weakened.
Confirmed 2027-01-02 (Claude): the full UI test suite passed on this branch, 3785 of 3785.
