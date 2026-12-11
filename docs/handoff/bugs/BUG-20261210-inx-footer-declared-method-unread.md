# BUG-20261210-inx-footer-declared-method-unread: The footer invocation's declared method is never read when the footer runs

Status: open
Severity: P3
Found: 2026-12-10, independent review (Claude Opus, finding P3.8) of `feature/1.3.0/inx-footer-exec@36482bb8c`; assessed by Claude Code (Claude Opus 5.5) at `feature/1.3.0/inx-footer-exec@abfe95e9e`
Where: `profiles/ic-files/tools/integrity-methods.yaml` (the vendor-footer invocation, `method: "0x0"`), `src/NvtFwCombiner.Profiles/IcFiles/StepLowering.VendorFooter.cs` (`AdmitVendorFooter`, `LowerVendorFooter`)
Observed: the schema checks the invocation's `method`, and the loader resolves it to `checksum32`. The footer step ignores it. `AdmitVendorFooter` takes the method-table row whose algorithm equals the intent's algorithm, and `LowerVendorFooter` writes that row's code. A changed `method` value therefore changes no behavior, and drift is not detected.
Expected: the declared integrity method and the executed method cannot differ silently.
Evidence: the requested fix refuses a footer whose intent algorithm differs from the invocation's declared method. That refusal would stop the `crc32`, `md5`, `sha1` and `sha256` footers, which tests pin with independent bytes today: `VendorFooterSharedHostTests.StandardMergeMatchesIndependentCompleteOutput` (16 rows), `IndependentFooterCoversSelectedLdcByte` (4 rows), `NameAndIndependentFooterShareCapturedInstant` (`sha256`), and the algorithm rows in `IcVendorOptionsDeclarationTests`. The private Golden case uses `checksum32` and would keep its bytes. The fix changes produced output bytes, so it was stopped under the task rule.
Owner: unassigned
Resolution: not fixed. It needs an owner decision. Option 1: the invocation's method is the only allowed method, so the INX footer offers only `checksum32`. Option 2: the capability's method table is the authority, and the invocation's `method` is removed or renamed to say it is a default only.
