# BUG-20261204-ldcred-perfect-reference-plan-pin: Perfect reference changes serialized bank preconditions

Status: open
Severity: P2
Found: 2026-12-04, Codex primary runtime, feature/1.3.0/ic-ldcred@dc817e742113bbb83ae4681a2ba1cac7d2684357
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.BankFingerprints.cs
Observed: EveryPublishedBankFingerprintMatchesItsCanonicalV2Plan fails six of eighteen selections. The six are NT51919, NT51929 and NT51932, each with 1-ic and 2-8-ic, banks=both.
Expected: A declared fingerprint must be compared with its declared input contract; a reference-sensitive runtime plan cannot silently replace the pinned case.
Evidence: 24ce7215c2fecf0d4915c95abbf0931ff1e5079a replaced the hand-built Perfect reference with the canonical count-aware builder to retain valid ILM size/CRC bytes. ldcred-pin3 reconstructs all six existing declaration hashes by changing only ScalarTransform.ExpectedBefore in a separate diagnostic plan. The tested runtime plan and inputs are never mutated.
Owner: IC integration host / firmware evidence owner
Resolution: Investigation only. No pin, case data or declaration changed. See report-ldcred.md for exact serialized values and recommendation.

All six selections change plan.operation[3].scalar-transform.expected-before (b-bank/normalize/relocate-tpb-dlm) from 294912 to 389632 and plan.operation[11].scalar-transform.expected-before (b-bank/restore/relocate-tpb-dlm) from 32768 to 127488. The three 1-ic selections additionally change index 4 (normalize/relocate-tpb-diff) from 446464 to 446720 and index 12 (restore/relocate-tpb-diff) from 184320 to 184576. No other serialized field is needed to explain the hash mismatch.
