# BUG-20261130-saved-rule-fake-required-field-diagnostic: Fake contract disagrees with canonical diagnostic precedence

Status: fixed
Severity: P2
Found: 2026-11-30, Codex (runtime model not exposed), while implementing nfc-editst at feature/1.3.0/saved-rule-steps-impl, owner base 8e577b837.
Where: `tests/NvtFwCombiner.Application.Tests/UiPorts/SavedRuleContractTests.cs`, `RefusedFormatHasNoEditableSession`.
Observed: The unchanged fake contract expects `UnknownField` for `schema-version: 1\nunexpected: true\n`. The canonical schema validator checks missing required properties before unknown properties and should return `MissingField` for `$.rule` instead.
Expected: A reusable contract must agree with the canonical format owner. Diagnostic precedence must not be replaced in an adapter to satisfy a fake.
Evidence: Static inspection of `IcSchemaValidator.Explain`, `SavedRuleReader.Read`, and `SavedRuleUiCodec.Read`. The real adapter now inherits the unchanged contract through linked sources. Host execution is required to confirm the mismatch; no dotnet command was authorized in this lane.
Owner: Host, shared UI contract and canonical format owners.
Resolution: The contract test now adds the unknown field to a complete document. The expectation and the validator did not change.
