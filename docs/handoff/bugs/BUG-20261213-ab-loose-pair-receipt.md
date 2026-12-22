# BUG-20261213-ab-loose-pair-receipt: CLI calls a loose AB pair a bundle

Status: fixing
Severity: P2
Found: 2026-12-13, Codex, work item 38 at feature/1.3.0/38-output-delivery@f9776ae11
Where: src/NvtFwCombiner.Cli/CliBundleOptions.cs:129
Observed: A Normal AB build using --loose-files prints a bundle directory and bundle heading for the primary and TPFW.
Expected: The receipt identifies the committed loose files and preserves report protection under work item 38.3 E.
Evidence: AtomicFileCompositionOutputWriter.CreatePairReceipt returns a two-artifact manifest. PrintReceiptAsync labels every manifest as a promoted folder.
Owner: Codex, feature/1.3.0/38-output-delivery
Resolution: Local receipt projection and CliOutputAndReportProtectionParity. Execution pending CI.
