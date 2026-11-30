# BUG-20261130-rx-golden-fixed-source-selection: Golden selection admits an incompatible fixed-source plan

Status: fixing
Severity: P2
Found: 2026-11-30, Codex primary runtime (model identifier unavailable), nfc-rx-bytes2, feature/1.3.0/rx-bytes at 30f51c5cb151b6466e6d2d113186be26b67be949 plus the existing lane patch.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleGoldenExecutionTests.Compilation.cs:103
Observed: Capacity-only selection includes both fixed-source and runtime-mapping NT51926 FW141 cascade declarations. The fixed plan rejects the actual ctrlram-source slot with DanglingReference on both certified views.
Expected: Compare the declaration admitting the product's resolved input slots; the runtime profile declares ctrlram-source in profiles/built-in/nt51926-ctrlram-replace-candidate/profiles/nt51926-ctrlram-replace-fw141-runtime-cascade.json:61.
Evidence: Owner-provided rx-bytes-host-0143.txt records both runtime-cascade selections as PASS and both fixed-source selections as DanglingReference. The sibling rx-general fixed-source comparison explicitly targets another profile.
Owner: nfc-rx-bytes2, feature/1.3.0/rx-bytes
Resolution: Local selection now checks plan UsesInputs against the product's resolved slots. Added positive/negative coverage for both views; host build/test/review remains required. No compiler or declaration change is necessary for this case.
