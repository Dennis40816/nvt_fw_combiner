# BUG-20261210-vendor-footer-not-reachable-from-app: Users cannot turn on the vendor footer in the app or the CLI

Status: open
Severity: P2
Found: 2026-12-10, independent review (Claude Opus, finding P2.2) of `feature/1.3.0/inx-footer-exec@36482bb8c`; confirmed by Claude Code (Claude Opus 5.5) at `feature/1.3.0/inx-footer-exec@abfe95e9e`
Where: `src/NvtFwCombiner.Desktop/Program.cs` (`CreatePresentationHostServices`), `src/NvtFwCombiner.Cli`, `src/NvtFwCombiner.Profiles/IcFiles/IcFileTreeLoader.VendorOptions.cs`, `src/NvtFwCombiner.Profiles/IcFiles/StepLowering.VendorFooter.cs`
Observed: the Standard Merge execution path carries the footer intent, but no production code creates a vendor options session. The desktop host passes no `IVendorOptionsSession`, so `VendorOptionsViewModel.FooterIntent` is always null. The CLI has no footer option. A user therefore cannot add the footer.
Expected: the owner decisions of 2026-12-12 (listed below) are implemented. A user then chooses the footer for each FlashCode output, in the app and in the CLI.
Evidence: `rg "new VendorOptionsSession" src` finds no production construction. `rg -i footer src/NvtFwCombiner.Cli src/NvtFwCombiner.Desktop` finds nothing. The footer runs only in tests: `VendorFooterSharedHostTests` and `IcRuleGoldenExecutionTests.PrivateFooterCaseMatchesCompleteGoldenAsync`.
Owner: unassigned
Resolution: partly fixed. The execution path is wired (see "Current state"). The session, the user choice and the other flows are not done.

## Current state (2026-12-14, `feature/1.3.0/inx-footer-exec`)

Wired in production code:

1. `MergePresentationViewModel.Execution.cs` passes `VendorOptions.FooterIntent` into `AcceptedCompositionExecutionRequest.FooterIntent` for Standard Merge.
2. `CompositionExecutionExperience` passes the intent to `AcceptedSessionCompositionExecution.BindVendorFooter`.
3. `BindVendorFooter` calls `ICanonicalDynamicCompilationAdapter.CompileVendorFooter`. `CompositionHostServices` supplies the Infrastructure adapter in production. The adapter calls `IcContractProjector.CompileVendorFooterHost`.
4. The engine runs the `AppendVendorFooter` operation with the run start time.

Not wired:

- No production `VendorOptionsSession`. The intent is therefore always null, and no user output gets a footer.
- No CLI footer option.

## Owner decisions of 2026-12-12 that are not implemented

The feature table `profiles/ic-files/catalog/customizations.yaml` (feature `NfcInxFooter`) already declares these rules. The code does not follow them yet.

1. The footer applies to every customized flow that produces a FlashCode, not only Standard Merge. Two places still allow only Standard Merge:
   - `IcFileTreeLoader.VendorOptions.cs:46` rejects a footer route whose workflow is not Standard Merge.
   - `StepLowering.VendorFooter.cs:20` lowers the footer only when the plan kind is Standard Merge.
2. Each FlashCode generation asks on the Gen page whether to add the footer. The choice is not remembered. An output with the footer gets the `INX` mark in its file name. The CLI needs an explicit option.
3. AB computes the footer for the main file and the A-side FlashCode separately.
4. The vendor switch stays behind the internal feature switch. Users cannot change the feature switch. The per-output question appears only when the IC has the feature.

Planned owners: requirement N-10 (INX footer through the shared footer path) and v3 item 55 (INX footer reading and writing). N-10 still says that AB puts the footer after the B code (owner 2026-12-11). Decision 3 above replaces that.

## History

- 2026-12-11: an assessment at `@55954066f` stopped before production wiring. The footer binding then existed only in the staged RuleRun path, and ADR 0087 forbade a production RuleRun root. The later 1.3.0 merges moved the footer binding into the shared Standard Merge execution path above.
