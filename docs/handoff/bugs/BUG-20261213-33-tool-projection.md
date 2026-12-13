# BUG-20261213-33-tool-projection: Tool inspection loses the missing footer setting

Status: fixed
Severity: P2
Found: 2026-12-13, Codex (GPT-6), tracing #966 CI at feature/1.3.0/33-route-publication@914f23de7.
Where: src/NvtFwCombiner.Profiles/IcFiles/IcRuleModel.cs:24-29 and src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Tools.cs:103-105.
Observed: Catalog projection evaluates static trace conditions during load. The route-level InvalidField error discards the missing fact and ReadToolFacts reports SelectionRejected.
Expected: Tool inspection returns ProjectionRejected with the original MissingFact and its source location in rules/standard-merge.yaml.
Evidence: IcBuiltInFirmwareToolsRefusalTests.ToolProjectionNamesTheMisspelledFooterSetting failed in #966. IcCatalogProjector.cs:69-70 retains the source error before the catalog wraps it.
Owner: Codex, feature/1.3.0/33-route-publication.
Resolution: The local patch preserves the projection error and passes the missing fact to ToolRefusal. Fixed 2026-12-13 by PC-Worker1 in the commit that adds this file. Release build passes; Bootstrap tests 316/316 (Group05.BankRuntime, Group08.AbPublicInspection, tool facts, focused adapters, saved-rule parent admission) and Infrastructure tests 17/17 pass.
