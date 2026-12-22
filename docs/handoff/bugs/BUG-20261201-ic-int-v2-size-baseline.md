# BUG-20261201-ic-int-v2-size-baseline: V2 compiler baseline was not reduced with its source

Status: fixing
Severity: P3
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: scripts/code_size_policy.py
Observed: Structure validation reports baseline 3446 against measured 3430.
Expected: The measured baseline must decrease with the type, without granting growth.
Evidence: a450b0195 already measures 3430 with baseline 3446; 8e1e6c884 measures 3446 with that baseline. The merge retained the switch source and stale baseline.
Owner: IC integration host
Resolution: Lowered only this entry to 3430 after local source edits. This is a source census, with host structure verification still required.
