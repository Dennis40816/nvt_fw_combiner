# BUG-20261130-ic-view-standard-views: NT51919 contract suppresses four product views

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identifier not exposed), lane nfc-ic-view3 at feature/1.3.0/ic-view@139eb4f42.
Where: profiles/ic-files/rules/standard-merge.yaml:374.
Observed: The NT51919 Standard Merge contract overrides inherited views with an empty list, yielding zero resolved views against four product views.
Expected: Preserve tp-source, dp-source, tp-output and dp-output from profiles/built-in/nt51929-standard-merge/profiles/nt51919-standard-merge.json:102.
Evidence: Host RegionAccessContract.ResolvedViews.Count difference is expected=4, actual=0.
Owner: primary session, feature/1.3.0/ic-view; host owns C# validation and R3 review.
Resolution: Local empty override removed; Python inheritance regression passes. Full C# contract comparison remains a host gate.
