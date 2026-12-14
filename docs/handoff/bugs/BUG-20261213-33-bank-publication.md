# BUG-20261213-33-bank-publication: Exact bank selection loses its catalog route

Status: fixed
Severity: P2
Found: 2026-12-13, Codex (GPT-6), tracing #966 CI at feature/1.3.0/33-route-publication@914f23de7.
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.BankSelection.cs:31 and IcBuiltInFirmwareRouteCompilation.CtrlRam.Ab.cs:85.
Observed: CompileCtrlRamBanks passes the candidate list's route to runtime admission. A copied row with an unrelated candidate fails the catalog reference check.
Expected: The exact count and bank selection retains the published route and matches direct compilation.
Evidence: Group05.BankRuntimeExactPublicationKeepsPriorityAndMatchesV2 failed in #966. IcPublishedPlanBinding.Runtime.cs:62-65 rejects the copied route as profile.v2.selection.stale.
Owner: Codex, feature/1.3.0/33-route-publication.
Resolution: The local patch carries the route and declaration from SelectDynamicDeclaration through compilation. Fixed 2026-12-13 by PC-Worker1 in the commit that adds this file. Release build passes; Bootstrap tests 316/316 (Group05.BankRuntime, Group08.AbPublicInspection, tool facts, focused adapters, saved-rule parent admission) and Infrastructure tests 17/17 pass.
