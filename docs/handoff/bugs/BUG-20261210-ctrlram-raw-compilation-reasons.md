# BUG-20261210-ctrlram-raw-compilation-reasons: Unrepresented CtrlRAM refusals have no Issues row

Status: fixed
Severity: P1
Found: 2026-12-10, primary Codex runtime, during repeat6 review fixes on `feature/1.3.0/ui-repeat6` above `1207d0d19`
Where: `MergeIssuePresentationViewModel.Refresh`, CtrlRAM no-session findings path
Observed: CtrlRAM Base compilation can return raw `replace.ctrlram.postbuild-category-unsupported` and `replace.ctrlram.no-mapped-region` issues without source-specific findings. The current no-session Issues path publishes findings only. Hidden card details then leave these reasons outside Issues.
Expected: Per the owner's 2026-12-10 decision, blocking reasons appear once in Issues, with a shared count.
Evidence: The impl4 queued run 3's exploratory NT51925 Base case returned these two raw issues. Its fixture did not reproduce a Common FW minimum refusal; that incorrect exploratory test was removed. `BuiltInFirmwareInspection` retains raw CtrlRAM compilation issues on Base; the context adapter does not create findings for every refusal.
Owner: primary Codex runtime, `feature/1.3.0/ui-repeat6`; existing Issues projection owner
Resolution: Fixed in #887: every compilation issue that no finding carries is listed; regression `SingleInvalidReferencePublishesItsIssueAndSharedCountOnce`. Today's rule is also covered by `InspectedInputsListAnOwnedIssueOnlyAsItsFinding` (#1307). Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: `MergeIssueProjection.PublishFindings` now includes retained compilation issues that have no exact producer-linked finding. A finding remains the sole displayed owner of its associated issue. Residual input refusals reuse existing input-help or generic localized input wording, while the Merge compilation fallback stays unchanged. The short unrecognized Base regression pins the code, English/Traditional Chinese sentence, sole Issues row and shared count. No source coordinates, accepted lengths or other missing diagnostic evidence are invented; richer producer evidence remains unavailable. Application and Infrastructure are unchanged.
