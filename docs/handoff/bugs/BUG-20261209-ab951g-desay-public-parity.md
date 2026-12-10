# BUG-20261209-ab951g-desay-public-parity: Desay public comparisons remain unresolved

Status: open
Severity: P1
Found: 2026-12-09, Codex primary runtime, while continuing PR-B at feature/1.3.0/nt51951-overlay-ab@405f6a7e9
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.AbFormatReport.cs
Observed: The NT51950 cascade/count=3/format=0x97/Dummy output has length 0xB7000 instead of V2's 0x100000. The entire shared prefix has zero differing bytes, the V2 tail is all FF, and all three B write-backs are within the prefix. Other 0x97 retained-authoring, report and refresh comparisons also remain red.
Expected: The owner's ab951g brief leaves Desay behavior and test expectations unchanged pending a decision.
Evidence: ab951g-pin1 diagnostic; ab951g-5 retains 11 failing 0x97 theory cases. The diagnostic source was removed after execution.
Owner: project owner, pending Desay decision
Resolution: No Desay behavior or assertion was changed in ab951g. This record does not authorize a fix or claim parity.
