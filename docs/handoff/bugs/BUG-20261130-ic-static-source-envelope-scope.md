# BUG-20261130-ic-static-source-envelope-scope: IC route declarations omit the profile-wide envelope scope

Status: open
Severity: P2
Found: 2026-11-30, Codex primary runtime, during nfc-swstat2 implementation on feature/1.3.0/ic-swstat2
Where: profiles/ic-files/ic/nt51950.yaml; profiles/ic-files/ic/nt51951.yaml; CanonicalDynamicRouteInventory.IsDynamic
Observed: The 256 KiB Standard Merge layouts declare source-envelope. The 512 KiB and 1024 KiB routes for each IC share that profile but omit the layout declaration. V2 classifies every route of the registration as dynamic through SourceEnvelopeBinding.
Expected: Exact route classification and source-envelope scope must be declared and agree across the migration, per ADR 0087 and the static-publication task.
Evidence: Restricted-YAML inventory finds 21 Standard/AB routes, seven directly dynamic declarations and four additional routes with undeclared envelope scope. IcStaticRoutePublicationTests.StaticAndDynamicCensusMatchesV2Declarations exposes the discrepancy; it has not been executed locally.
Owner: host / IC declaration owner
Resolution: The static adapter refuses these four routes with CompilationContract.SourceEnvelopeScope. No declaration or V2 behavior was changed. The host must decide and declare the scope before completing parity.
