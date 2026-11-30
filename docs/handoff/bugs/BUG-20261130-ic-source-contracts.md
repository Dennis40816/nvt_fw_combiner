# BUG-20261130-ic-source-contracts: IC declarations omit source admission contracts

Status: fixing
Severity: P2
Found: 2026-11-30, Codex primary session (runtime model not exposed), implementing owner lane nfc-env-dlm at feature/1.3.0/env-dlm@e913ff16556032fbdc01f4e5043c6bacf45ab293.
Where: IcRuleCompiler, V2RuleInputGeometry, IC layouts and route comparison fixtures.
Observed: Template-bound DP/reference envelopes are not declared by IC layouts. Dynamic DiffDLM source validations come from a resolved host placement policy, and the comparison does not independently check the full active stride or nonuniform records.
Expected: Declare both contracts in IC data, lower through existing Domain/Profiles owners, and detect IC-only drift while the catalog stays unchanged, per the owner's nfc-env-dlm brief.
Evidence: Existing built-in sourceEnvelopeBinding declarations, LegacyCombinerDiffDlmPolicy.GetRequiredSourceLength, BuiltInCtrlRamAuthoringAdapter.V2, and IcRuleCompiler.PlacedWrites.
Owner: primary session, feature/1.3.0/env-dlm; host builds, tests and reviews.
Resolution: Local patch and positive/negative tests prepared. Python formatter/checker validation passed; C# and Golden execution remain host gates because dotnet is prohibited in this lane.
