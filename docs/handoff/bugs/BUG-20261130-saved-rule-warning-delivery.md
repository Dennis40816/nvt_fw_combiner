# BUG-20261130-saved-rule-warning-delivery: Saved Rule size warnings are not requested

Status: implemented; host build, regression execution and review pending
Severity: P2
Found: 2026-11-30, Codex, while inspecting feature/1.3.0/rule-warnings at eba9fdece
Where: src/NvtFwCombiner.Application/Composition/UserRules/SavedRunCheckPolicy.cs
Observed: The saved check request omits RequestedOutputLength, so the canonical classifier cannot emit OutputLengthNotDeclared for a saved plan capacity outside the declared sizes.
Expected: Saved fixed-layout runs compare the final output length with declared IC sizes and retain the canonical warning in the Application result and CLI. General Merge accepts any positive requested capacity under ADR 0019. Warning locations contain only observed coordinates; a known input slot alone does not imply a byte range. Loose BIN plus report requests remain refused before publication.
Evidence: UserRuleCheckClassifier emits the warning only for an explicit RequestedOutputLength; the policy previously passed only DpVersion.
Owner: nfc-warnrep, feature/1.3.0/rule-warnings
Resolution: The existing classifier receives final output length separately from the unchanged write-bound input. Saved checks preserve classifier evidence without fabricated ranges. The unused RuleRun report serializer and its artifact tests are removed. Existing report-refusal tests remain. Host build, regression execution and review are pending; no output-byte behavior changes.
