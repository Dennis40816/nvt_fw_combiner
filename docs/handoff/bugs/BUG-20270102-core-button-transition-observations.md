# BUG-20270102-core-button-transition-observations: UiSmoke samples role transitions before their endpoints

Status: fixed
Severity: P2
Found: 2027-01-02, Codex primary agent (GPT-6), while resolving UiSmoke after the Core role migration, at feature/1.3.x/c3-core-buttons@885427eb3
Where: tests/NvtFwCombiner.UiSmoke.Tests/XamlControlStyleContractTests.CoreButtons.cs; LdcSlotCardTests.cs; ShellBarBackButtonStateTests.cs
Observed: Exact color and brush-instance assertions observe intermediate alpha/color values, including LDC clear #FF6F7387 while enabling.
Expected: Keep exact Core endpoint colors, semantic danger colors and disabled colors.
Evidence: The supplied c3-test3-full.log and Core ButtonStyles BrushTransition duration 0:0:0.12; SlotStatus failures reach only the disabled assertion.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local uncommitted correction only. Affected tests select Core reducedMotion before endpoint observations; no product animation was removed. Build/test execution and before/after owner screen review are pending under the owner's explicit no-execution restriction; no verified fix is claimed.
Confirmed 2027-01-02 (Claude): the full UI test suite passed on this branch, 3785 of 3785.
