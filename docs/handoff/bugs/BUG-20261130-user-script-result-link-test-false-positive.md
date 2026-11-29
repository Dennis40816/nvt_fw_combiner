# BUG-20261130-user-script-result-link-test-false-positive: malformed target hides a missing link guard

Status: fixed
Severity: P2
Found: 2026-11-30, independent `gpt-6-astra` review, at `feature/1.3.0/script-host`@`fa1795729edf48b57d0326d164cd73e4b91fc4f8` plus the uncommitted patch
Where: `tests/NvtFwCombiner.Infrastructure.Tests/UserScripts/UserScriptHostTests.Failures.cs`, `LinkedFilesCannotSupplyProtocolOutput`
Observed: the result-link fixture target contained only byte 9, so following it would still produce `UnreadableResult` from malformed JSON. The test could pass after link rejection regressed.
Expected: a valid JSON target must be rejected because it is linked, with complete target bytes unchanged.
Evidence: source inspection only; no tests ran.
Owner: primary Codex runtime, script-host lane
Resolution: changed the result target to valid UTF-8 `{}` and asserted the complete `targetBytes`. Independent source confirmation: file SHA-256 `DF63FD146A4C1192C370921FC645A32CA3FB0AFB1BEC6EABC0443DCAD1CDB63A`. Runtime execution remains a host gate; no red/green claim.
