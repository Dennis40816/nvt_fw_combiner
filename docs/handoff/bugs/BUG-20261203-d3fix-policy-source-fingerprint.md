# BUG-20261203-d3fix-policy-source-fingerprint: IC source identity conflicts with V2 policy admission

Status: open
Severity: P1
Found: 2026-12-03, primary Codex, during d3fix at feature/1.3.0/ic-d3fix@17535b098
Where: IcBuiltInFirmwareSource.Static.Publication.cs; Dynamic.Publication.cs:156; CanonicalCapabilityCatalogSource.cs:132/163; IcDisclosureDefaultSelectionTests.cs:45
Observed: IC fingerprints use the admitted IC unit hash; policy and the expected V2 comparison retain the V2 definition hash. Catalog admission refuses the mismatch; eight summary tests rebind an already IC-bound composition; eighteen AB compilation/default signatures expose CapabilityFingerprint differences.
Expected: Preserve source-derived identity, immutable binding and reviewed policy admission. A source migration cannot rewrite published identity or comparison allowances without authority.
Evidence: Original catalog and summary failures; explicit CapabilityFingerprint differences for all twelve AB compilation signatures and six default-discovery signatures; ComputeMapBoundFingerprint and PublishDynamicContract source inputs.
Owner: integration host / owner
Resolution: Blocked by d3fix hard rules. No identity, policy, PlanId, plan pin, comparison allowance, expected byte or hash changed. The six Standard fixture signatures may expose the same independent identity blocker after their dispatch is repaired; host execution must establish their next failure.
