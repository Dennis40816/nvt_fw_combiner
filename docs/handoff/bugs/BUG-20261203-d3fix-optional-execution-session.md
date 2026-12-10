# BUG-20261203-d3fix-optional-execution-session: Optional-capacity byte tests omit naming admission

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-03, primary Codex, during d3fix at feature/1.3.0/ic-d3fix@17535b098
Where: IcRuleOutputBytesTests.OptionalGroupCapacity.cs; CompositionRunRequest.cs:374
Observed: Both NT51928 DP lengths construct a normal-naming run with a null session and fail before execution.
Expected: Execute candidate and reference plans through the sibling RuleRun bridge with one accepted inspection and current admission.
Evidence: d3fix-d3-Bootstrap.txt records both ArgumentException failures; the session parameter was null in source.
Owner: d3fix
Resolution: Prepare a real V2 Standard Merge session through the existing authoring owner, then execute the V2 and IC plans through ExecuteAsync. Preserve the original expected length and hash prefix; add complete byte and SHA-256 equality against the 256-KiB DP control. No dotnet execution was authorized.
