# BUG-20261205-fixed-end-flag-test-contract-drift: Fixed end-flag declarations leave retained comparison expectations stale

Status: fixing
Severity: P2
Found: 2026-12-05, primary Codex (runtime model not exposed), while completing fbk2 at `80b7a15d1`.
Where: Bootstrap metadata comparison, full-image, migration inventory and read-fixture tests; Domain locator outcome construction test.
Observed: `4bf655b6` narrows IC locators and shrinks the shared migration inventory, while retained JSON declarations remain broad. The fbk1 base log has 54 exact locator differences, one NT51926 route comparison failure and two legacy-read expectations. Broader coverage exposes consumers and fixtures with the same stale authority assumptions. `80b7a15d1` also adds a locator-outcome constructor argument without updating its reflection test.
Expected: Tests distinguish the accepted fixed declarations from the four pending compatibility families, pin every intentional retained-JSON difference, and validate current construction invariants without depending on private reflection arity.
Evidence: `git show 4bf655b6` changes the native locators, embedded metadata envelopes and migration inventory together; `fbk1-base1-Bootstrap.txt`; `fbk2-pin1-Domain.txt`; `fbk2-pin1-Bootstrap.txt`.
Owner: fbk2, `feature/1.3.0/ic-cln1`.
Resolution: `fbk2-pin3` passes all 161 structural comparison rows, the NT51926 replacement-declaration test, the revised three migration-read cases, the affected consumer cases, all ten static-publication cases and the Domain construction invariant. Two final fixture corrections (`CanonicalFullImageMetadataTests.cs`, `NvtEndFlagDeclarationTests.cs`) remain unbuilt/unrun after the four-call runner budget. The broad Bootstrap sweep still has 1506 retained-V2 native-count failures, 110 read-area declaration differences and 139 other V2 host comparison failures. Frozen output/source-identity gates are not weakened; host follow-up is required.
