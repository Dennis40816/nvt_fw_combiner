# BUG-20261130-last6-general-dp-declaration: General Replace imports the protected CtrlRAM tail

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex runtime, while implementing nfc-last6 on feature/1.3.0/last6 at 636236e436d838c58a71ac23bf7452777779bdfd.
Where: ic/nt51926.yaml, nt51926-general-replace-full-flash-256k; rules/general-replace.yaml.
Observed: The fixture requests DP bytes authorized by the product candidate, but the imported layout contains hidden full-flash-dp-code and its mapping root ends at 0x3C000. The imported name also belongs to the CtrlRAM profile.
Expected: The exact General candidate uses general-replace-full-flash-dp-code, flash [0x3E000,0x40000), explicit-range, and nt51926-general-replace.bin. TP still requires an approved refresh stage.
Evidence: nt51926-general-replace-dp-single-candidate.json:98; family nt51926-ctrlram-replace.json:535 and :698; the owner-supplied InvalidField route output.
Owner: nfc-last6, feature/1.3.0/last6.
Resolution: Added the product's General tail and a separate candidate plan/naming binding, retaining the existing shared General rule. The output-image root bounds explicit whitelisted physical regions; shared General admission still refuses TP and protected regions. Added equality, DIFF and missing-fact coverage. Python data checks pass; host C# gates remain pending.
