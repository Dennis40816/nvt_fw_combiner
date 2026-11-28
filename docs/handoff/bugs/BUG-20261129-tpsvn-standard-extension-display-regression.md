# BUG-20261129-tpsvn-standard-extension-display-regression: Extension Error loses existing TP SVN display

Status: fixed on `feature/1.3.0/ui-tpsvn`; merge pending
Severity: P2
Found: 2026-11-29, independent Codex/gpt-6-astra static review, while reviewing the local nfc-tpsvn patch based on e02f01df4fd85cffe904693b2aebd01d7b8064bc
Where: src/NvtFwCombiner.Application/Authoring/AuthoringInputSlotInspection.cs; src/NvtFwCombiner.Infrastructure/Composition/BuiltInFirmwareInspection.cs
Observed: The first transport candidate published an empty collection for a readable Standard TP with an unaccepted extension, suppressing the previously visible same-capture TP SVN fact.
Expected: Preserve existing screen values, extension Error, null accepted stamp/inspection, absent accepted bytes and Build refusal, under the 2026-11-29 conditions agreed with the UI session.
Evidence: Static comparison with the base: display used the captured image and exact plan independently of the extension Error. The regression uses a readable TP capture with a rejected extension; no test was executed.
Owner: nfc-tpsvn, feature/1.3.0/ui-tpsvn
Resolution: Fixed on `feature/1.3.0/ui-tpsvn`, merge pending. The Standard workflow owner retains the display observation from the readable capture after workflow-neutral slot inspection, for both content and extension-error paths. Display and adopted session share the same instance, with no additional source read or content admission. StandardTpExtensionErrorRetainsItsDisplayObservationWithoutAcceptingContent records the complete transport, admission and read-count expectations. The host test run is recorded in the pull request.
