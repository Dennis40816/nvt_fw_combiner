# BUG-20261130-gm4-cli-option-values: General Merge silently replaces duplicate scalar options

Status: fixing
Severity: P2
Found: 2026-11-30, Codex, during nfc-gm4cli at feature/1.3.0/gm4-cli@eba9fdeceb3ed21ea0e60946fc6ba51786bb1a5f
Where: src/NvtFwCombiner.Cli/MergeCliCommandHandler.Options.cs, TryParseOptions
Observed: By inspection, later --size/--fill values replace earlier ones, and an option token can be consumed as a value.
Expected: Usage error 64 identifying a duplicate option or missing value, consistent with the existing CliOptionParser and GM4-20.
Evidence: GeneralMergeRejectsDuplicateInitializerOptions and GeneralMergeRejectsOptionTokenAsValue; tests have not run.
Owner: nfc-gm4cli, feature/1.3.0/gm4-cli
Resolution: Local patch reuses CliOptionParser and removes the duplicate parser; host build, tests, and review remain pending.
