# BUG-20261130-ic-static-profile-payload-incomplete: Static publication lacks exact profile payload declarations

Status: open
Severity: P2
Found: 2026-11-30, Codex primary runtime, during nfc-swstat2 implementation on feature/1.3.0/ic-swstat2
Where: IcMetadataBindingProjection; IC metadata bindings and full-image read-views; static AB route publications
Observed: Located-field bindings retain targets and uses but no profile-owned evidence list. For example, the Standard Merge firmware-config binding selects 18 targets while its full-image inspection binding selects two. The inspection declaration cannot supply the complete profile binding. The three static AB publications also omit Ab.IsFullySymmetric and additional-delivery declarations.
Expected: Complete product parity must retain exact metadata values, purposes and binding evidence, AB declaration and deliveries, per the static-publication task and ADR 0087/0088. Plan equality alone does not supply these facts.
Evidence: IC schema and IcMetadataBindingProjection inspection; the NT51929 Standard Merge profile and corresponding located-field/read-view declarations. New Bootstrap publication gates report product refusal instead of passing it. No C# execution was performed locally.
Owner: host / IC declaration owner
Resolution: The adapter retains typed metadata or Profile.Ab/AdditionalDeliveries refusals. Declarations and V2 behavior remain unchanged; the host must supply the missing exact profile payload before a publication-parity pass.

## Static-facts implementation evidence (2026-11-30)

The nfc-stfacts source inventory also found that the located-field binding IDs
`nt51927-type927-tp-flash-header-read-model` and
`nt51927-type927-tp-flash-header-copy-reference` differ from the V2 profile IDs
`nt51927-927-tp-flash-header-read-model` and
`nt51927-927-tp-flash-header-copy-reference`. A profile binding cannot be located
by ID equality, nor may an alias be inferred. The IC published profile now needs
the V2 binding's explicit space, structure and purposes as well as its binding ID,
exact map source, targets and evidence. These are copied declarations, not an
alias rule. Local completion and C# runtime evidence remain separate; host
verification is still required before closing this record.
