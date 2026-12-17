# BUG-20261216-customized-script-input-name: Accepted-session globals expose the report binding instead of the mapping name

Status: fixed
Severity: P2
Found: 2026-12-16, primary agent with inherited model, during final example-path inspection on feature/1.3.0/ui-scripts-run at 44b6aeaf2 plus local patch
Where: src/NvtFwCombiner.Application/Composition/CompositionRunService.UserScripts.cs, CreateGlobalScriptRequest
Observed: AcceptedSessionExecutionInputs.CreateGeneralBindings recreates report-safe BindingId from AddressSpaceId. Forwarding that ID as the protocol slot made a normal script reading its mapping name fail.
Expected: The user-script contract supplies original captures under the retained mapping binding name, as documented in docs/user-scripts/README.md.
Evidence: CreateCompiledBinding uses AddressSpaceId for report BindingId; General Merge planner independently declares the canonical mapping binding ID in the retained General execution plan. The real-run UI regression now reads the original input by the exact first mapping name and compares the complete output and unchanged original.
Owner: primary agent, feature/1.3.0/ui-scripts-run
Resolution: The accepted-session script request reuses ResolvedCapability.GeneralExecutionPlan.InputBindings. Low-level protocol callers retain their explicit BindingId; existing reports and runs without script intent are unchanged. Narrow checks are recorded in the UI-SCRIPTS-RUN-PR1 review record.
