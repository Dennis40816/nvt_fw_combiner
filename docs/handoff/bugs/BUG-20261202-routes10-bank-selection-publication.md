# BUG-20261202-routes10-bank-selection-publication: Published Both selection does not admit A and B requests

Status: open
Severity: P1
Found: 2026-12-02, primary Codex, during nfc-routes10, at feature/1.3.0/ic-routes10@b1ce59c8eb6f695296a70df730056280c129529f.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.DynamicMatrix.cs:97; profiles/ic-files/catalog/routes-nt51950-part2.yaml:121; profiles/ic-files/catalog/routes-nt51951-part1.yaml:872.
Observed: Eight A/B comparison cases cannot find a declaration. All four partial AB Replace routes publish only setting.banks=both, with empty request-facts. A selects a distinct layout/plan; B retains the layout/plan but changes the bank fact. DynamicDeclaration matches the exact plan and authored facts. The V2 bank definition itself accepts one or two selected banks.
Expected: Each supported bank request must have exact publication/plan authority, and the helper must select exactly one genuinely applicable declaration.
Evidence: Host routes-rt17.txt at 8ddbfc37c; ic/nt51950.yaml:1943-2015; V2CompositionPlanCompiler.RuntimeReferenceReplace.Banks.cs:97-157; IcBuiltInFirmwareSource.Dynamic.Banks.cs:21 selects declaration.Facts; IcRuleCompiler.BankReplace.cs:142 rejects mismatched selected banks; IcPublishedPlanBinding.cs:50 compares the complete executable plan digest.
Owner: unassigned; publication/admission owner.
Resolution: Unresolved. Selecting the Both declaration by binding alone cannot fix execution: it then rejects A/B bank requests. Reusing its fingerprint for a different selected-bank plan would weaken admission. The owner must decide the declaration/pin or runtime-admission change; the lane explicitly forbids changing published identity/pins. No helper or publication was changed.
