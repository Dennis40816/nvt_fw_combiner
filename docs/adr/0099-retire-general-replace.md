# ADR 0099: Retire General Replace

- Status: Accepted
- Date: 2026-12-12 (owner approval at 14:09, item 44)
- Supersedes: [ADR 0009](0009-general-replace-binary-patch-authoring.md)
- Amends: the decisions listed below only within their General Replace scope

## Decision

The owner retired Customized Replace and approved removing the only published
General Replace route, NT51926 single-IC DP-only full Flash, selection 0.
Hiding the entry alone would leave an executable candidate, trusted parent and
firmware declarations in the product. Remove those authorities together.
Standard Merge, AB Merge, General Merge and CtrlRAM Replace remain.

| ADRs | Retired scope | Retained authority |
| --- | --- | --- |
| 0003, 0004, [0005](0005-replace-personas-and-general-mapping.md), 0015 | General Replace persona, mapping envelope and plan-only Preview | One composition engine, profile access rules and compiled plans. General Merge copies explicit ranges into a blank image. CtrlRAM Replace clones an immutable reference and writes only approved regions and processor ranges. |
| 0014, 0027 | Firmware-aware patch mappings and their Build orchestration | Standalone raw Hex Editor and evidence-preserving execution |
| 0020, 0055 | NT51926 DP-only candidate, TP expansion and conditional POSTBUILD diagnostics | CtrlRAM reference admission, processor constraints and bank write authority |
| 0044, 0045, 0047, 0048, 0049 | General Replace file lifecycle, projection, mapping admission, readiness and preload | General Merge selected-file snapshots, mapping and resource limits, and other workflows' input and preload contracts |
| 0046, 0072, 0077, 0084 | General Replace specialization, event-buffer projection, registration and candidate comparisons | Source and plan identity boundaries, remaining configuration and catalog decisions, and NT51925 support limits |
| 0091 | The sole earlier parent belonged to the retired route and grants no admission | Parent identity remains exact. General Merge accepts no earlier parent. |

## Compatibility

The former CLI command remains unknown. Saved Rule v2 inspection accepts only
General Merge and rejects retired documents with `saved-rule.v2.contract-invalid`.
Removing IC declarations changes the tree digest that binds General Merge
parents. Review and save affected rules again against the installed parent.
There is no automatic conversion. Published run reports, including diagnostic
previews, remain readable.

## Evidence

Archive the original 94 routes and 118 executable-plan fingerprints. Exclude
only the approved selection from current comparison, leaving 93 routes and
117 fingerprints. Rebind source identities without changing the remaining
plans, outcomes, write ranges or bytes. Verify the four retained workflows,
Saved Rule refusal and report history. All 26 Golden output contracts,
including four AB cases, remain required for release.
