# BUG-20261130-last6-ab-merge-fact-lowering: AB Merge loses input length and relocation authority

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex runtime, while implementing nfc-last6 on feature/1.3.0/last6 at 636236e436d838c58a71ac23bf7452777779bdfd.
Where: IcRuleCompiler.AppendPrimitive; parts/nt51929.facts.yaml; rules/ab-merge.nt51929.yaml.
Observed: The host reports DIFF for NT51919, NT51929 and NT51932: missing allowed input lengths and Fixed addend authority on three bank transforms.
Expected: The built-in AB profiles require exact resolved-map capacity and RegionInstanceDelta(a-bank, b-bank), with unchanged numeric addends.
Evidence: nt51929-ab-merge.json:56 and :421; the owner-supplied g2-rule-exec route output.
Owner: nfc-last6, feature/1.3.0/last6.
Resolution: Added explicit size and source declarations; Merge and Replace reuse one checked bank-delta helper. Added three-member equality, authority DIFF, missing-fact and oversized-input tests. Python data checks pass; C# build and unchanged Golden execution remain for the host.
