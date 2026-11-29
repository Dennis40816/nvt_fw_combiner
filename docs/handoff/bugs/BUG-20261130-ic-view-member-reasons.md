# BUG-20261130-ic-view-member-reasons: Cross bindings retain the other member's reason

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identifier not exposed), lane nfc-ic-view3 at feature/1.3.0/ic-view@139eb4f42.
Where: profiles/ic-files/ic/nt51917.yaml:825 and profiles/ic-files/ic/nt51927.yaml:805.
Observed: Cross Standard Merge bindings select the contract reason of the other member despite the product selecting reasons by effective IC.
Expected: Use each IC's existing binding contract and preserve the exact member-specific TP and DP reasons from its product profile.
Evidence: Host full-contract comparison reports opposite NT51917 and NT51927 DP reason values; TP reasons are also distinct.
Owner: primary session, feature/1.3.0/ic-view; host owns C# validation and R3 review.
Resolution: Local binding contract references corrected without a schema extension; Python member-binding regressions pass.
