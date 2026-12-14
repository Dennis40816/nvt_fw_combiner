# BUG-20261210-inx-footer-run-id-customer-like-name: The new vendor options catalog repeats a customer-like invocation id

Status: open
Severity: P3
Found: 2026-12-10, independent review (Claude Opus, finding P3.9) of `feature/1.3.0/inx-footer-exec@36482bb8c`; recorded by Claude Code (Claude Opus 5.5) at `feature/1.3.0/inx-footer-exec@abfe95e9e`
Where: `profiles/ic-files/catalog/vendor-options.yaml:15` (`run`)
Observed: the INX capability's `run` value repeats the existing vendor-footer invocation id from `profiles/ic-files/tools/integrity-methods.yaml`. That id names one IC, one AB route and a customer-like name, although the capability serves 15 Standard Merge routes. The same id already appears in nine `profiles/ic-files/parts/*.facts.yaml` files.
Expected: new declarations use neutral identifiers that describe what they do.
Evidence: code reading of the files above.
Owner: unassigned
Resolution: not fixed, by task decision. A rename changes the locked IC sources and therefore every CtrlRAM Replace capability fingerprint (see BUG-20261210-inx-ctrlram-fingerprint-cause-unrecorded). It needs its own reviewed change.
