# BUG-20261226-vendor-bundle-name: A footer mark counts as a manual edit

Status: fixed
Severity: P2
Found: 2026-12-26, Codex GPT-6, confirming the delivery brief on feature/1.3.x/vendor-delivery-facts@f61a09b32651
Where: OutputDeliveryConfirmationViewModel.cs:486-488 and OutputDeliveryConfirmationViewModel.NameEditing.cs:86-111
Observed: Bundle confirmation passes the marked name as an override of the plain suggestion.
Expected: Only a user edit sets OutputNamingSummary.IsExplicitOverride under ADRs 0050 and 0100.
Evidence: CompositionOutputBundleIntent.cs:22-40 applies overrides before the mark. OutputNameResolution.cs:14-23 records each override in the report.
Owner: Codex, feature/1.3.x/vendor-delivery-facts
Resolution: Fixed on feature/1.3.x/vendor-delivery-facts. VendorBundleReportsOnlyUserEdits covers it.

## Admission

- R2, local change to the vendor port. Codex owns the host resolver, vendor session and port, vendor and confirmation view models, the UI test and this record.
- Searched for ResolveOutputFileName, CreateBundleIntent, WithExplicitOverride and VendorFooterOutputNaming.Apply. Reuse AcceptedSessionCompositionExecution.ResolveVendorFooter and CompositionOutputBundleProposal.CreateIntent. Extend IVendorOptionsSession to pass the resolved definition through the dialog.
- Check automatic and edited names in the report and the delivered path. Keep destination validation on the marked names. No change to output bytes, ranges, ordering, integrity, naming policy, folders or support.
- Review the frozen diff and run the focused UI, session and architecture checks before integration.
