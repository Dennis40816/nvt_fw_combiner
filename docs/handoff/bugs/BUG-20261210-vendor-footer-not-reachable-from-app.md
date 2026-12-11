# BUG-20261210-vendor-footer-not-reachable-from-app: The vendor footer is not reachable from the app or the CLI

Status: open
Severity: P2
Found: 2026-12-10, independent review (Claude Opus, finding P2.2) of `feature/1.3.0/inx-footer-exec@36482bb8c`; confirmed by Claude Code (Claude Opus 5.5) at `feature/1.3.0/inx-footer-exec@abfe95e9e`
Where: `src/NvtFwCombiner.Desktop/Program.cs` (`CreatePresentationHostServices`), `src/NvtFwCombiner.Application/RuleRun/RuleRunContracts.cs` (`RuleRunRequest.FooterIntent`)
Observed: no production composition root constructs `RuleRunApplicationStages`, `IcRuleRunAdapter` or `VendorOptionsSession`. Only tests set `RuleRunRequest.FooterIntent`. The desktop host passes no vendor options session, so `PresentationHostServices.VendorOptionsSession` stays null. The CLI has no footer option. The app and the CLI therefore run Standard Merge without the footer step.
Expected: a user can enable the INX footer on the NT51929 Standard Merge route through the app, as the branch goal describes. Until then, the pull request claims only declaration and test-host execution.
Evidence: `rg "new RuleRunApplicationStages|new IcRuleRunAdapter|new VendorOptionsSession|FooterIntent =" src` finds no production construction or assignment. The footer runs only in `VendorFooterSharedHostTests` and `IcRuleGoldenExecutionTests.PrivateFooterCaseMatchesCompleteGoldenAsync`. These tests build the rule-run host with `CompiledCompositionTestFactory` and an injected built-in admission.
Owner: unassigned
Resolution: not fixed. The task did not authorize new production wiring.

## Assessment (2026-12-11)

A later task asked to wire the footer into the app and the CLI with the smallest change and no second semantic path. Claude Code (Claude Opus 5.5) assessed it at `feature/1.3.0/inx-footer-exec@55954066f` and stopped before any production change. The wiring needs owner decisions first.

- The app and the CLI run Standard Merge through `ICompositionExecution`, in `CompositionExecutionExperience.ExecuteStandardMergeAsync`. The footer binding exists only in the staged RuleRun path, in `IcRuleRunAdapter.BindVendorFooter`.
- No production root may register RuleRun before the switch pull request of ADR 0087. `RuleRunBoundaryTests.CompositionRootsDoNotRegisterRuleRun` enforces this.
- RuleRun also has no production built-in admission. Only tests supply the `admitBuiltIn` delegate of `IcRuleRunAdapter`.
- The Standard Merge capability is compiled during authoring from the accepted input lengths, in `IcBuiltInFirmwareRouteCompilation.CompilePublishedPlan`. A footer binding inside `ICompositionExecution` must rebuild that selection and compile request in a second place.
- Root `AGENTS.md` allows a second semantic path only with an approved migration seam and a deletion milestone. ADR 0092 leaves the production adapter and the Standard Merge wiring to a later admission.
- A reachable footer ships footer bytes under the unchanged capability fingerprint and publication status of the route. That is the open support-status question (independent review finding P2.4).

Options for the owner:

1. Keep the footer unreachable until the RuleRun switch. The switch supplies the built-in admission and one `run` service for both entry points. The pull request then claims only the declarations and the test-host execution.
2. Approve a temporary seam in `ICompositionExecution`, deleted at the RuleRun switch. It needs an Application port for the footer compilation and an Infrastructure adapter that reuses `IcContractProjector.CompileVendorFooterHost`. It also needs the run instant passed to the engine, a CLI footer option and the Desktop vendor session for each IC and mode. The P2.4 support decision comes first.
