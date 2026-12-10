# BUG-20261204-ldcred-ab-static-trace-expectation: AB LDC tests expect unpublished successful selections

Status: fixed (local patch; host review pending)
Severity: P2
Found: 2026-12-04, Codex primary runtime, feature/1.3.0/ic-ldcred@dc817e742113bbb83ae4681a2ba1cac7d2684357
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.Ldc.cs and LdcIntegrity.cs
Observed: Twelve rows require successful AB LDC selection despite the published static trace lacking its validation. The selector returns MissingFact / StaticTrace.Validations.
Expected: The retained public V2 route is the reference. It refuses ldc-input with profile.v2.plan.input-selection-invalid; IC must preserve the complete public issue.
Evidence: Success expectations originate in 403bfbad5; 6374bb453 applies AB static trace admission. ldcred-pin3 compares all twelve original failed row identities with passed rows, with complete public issue comparison. Existing Standard bytes and write-range assertions remain.
Owner: IC integration host
Resolution: Tests retain every row and assert static selection refusal plus complete public V2/IC refusal equality. No route, pin, firmware bytes, or allowed difference changed.
