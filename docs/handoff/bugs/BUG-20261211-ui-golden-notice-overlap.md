# BUG-20261211-ui-golden-notice-overlap: Floating Golden notice overlaps Issues text

Status: fixed
Severity: P2
Found: 2026-12-11, Codex (model identifier not exposed), during the owner-authorized UI notice task, at feature/1.3.0/ui-golden-notice@b4b68a7bb3baa137d13e237bb5ad0f9f3a40ea2f
Where: src/NvtFwCombiner.Presentation.Avalonia/Views/BuildActions.axaml:33; MainWindow.axaml:257
Observed: At 1280 x 1000, the transparent notice floats over the CtrlRAM Replace Issues source chip. The four before captures place the notice inside the Issues bounds.
Expected: The owner's brief requires readable notice text, preserving its automation name and the Build button, badge and anchor.
Evidence: golden-notice-before-lf: GoldenNoticeCaptureTests, 4 passed. Fixture: nt51950-fw200-single-auto-prj-676-20260717, TP Base with Normal and VN CtrlRAM inputs.
Owner: Codex, feature/1.3.0/ui-golden-notice
Resolution: Uncommitted local patch. Reused Border.surface around the notice with padding; retained the text, automation name, Build button, badge and anchor. golden-notice-verify passed formatting, build, Architecture 702/702 and UiSmoke 441/441. golden-notice-after passed 4/4 captures; all four after images were inspected and show an opaque themed notice without text bleeding through. The temporary capture source was archived outside the worktree as requested and removed locally.

Admission: R1, Presentation only, local uncommitted patch for the author session. Reuse the existing BuildActions notice and Border.surface role from MainWindowControlStyles.axaml; no firmware, output-byte, range, order, integrity or support changes. Merge already hosts its notice in OutputLayoutPanel.Footer and leaves the shared floating notice hidden. No integration or publication is authorized.

Searched: OutputVerificationNotice and BuildRail in src/tests; railAction in MainWindowButtonStyles.axaml; Border.surface in MainWindowControlStyles.axaml; tp-input in UiSmoke tests. Disposition: reuse. CtrlRamTpOnlyLayoutTests already loads the reproduction scene and now checks the notice background opacity.

Scoped review: Reviewed the final local diff against b4b68a7bb3baa137d13e237bb5ad0f9f3a40ea2f. The surface role resolves NfcSurfaceBrush, NfcBorderBrush and NfcSurfaceCornerRadius; no color or corner literals were added. Both parent and text retain the visibility binding, so Merge's hidden rail notice consumes no space. Build row placement and badge geometry are unchanged. No existing layout assertions required updating. Firmware semantics are unchanged. This is a local author review, not an independent integration review.

Reviewed content SHA-256: BuildActions.axaml = 66A782948BC30074C49B5D781CE0A210EA79D9575452AE4F975D54FE944D1863; CtrlRamTpOnlyLayoutTests.cs = D8771F0007B9776CB8F478A0CD8B32B5F713099EE79EC2D94E761FB649C6290E.

Duplication: No production notice or surface concept copies added or removed. One temporary capture copy was added and removed from the worktree; its requested external archive remains for the author session.
