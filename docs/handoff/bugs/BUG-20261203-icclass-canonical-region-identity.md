# BUG-20261203-icclass-canonical-region-identity: Dynamic projection retains duplicate canonical region instances

Status: fixing
Severity: P2
Found: 2026-12-03, primary Codex agent (runtime model not exposed), during icclass diagnosis, at feature/1.3.0/ic-class@4d465e67e26a2f966029469ce076cb931302b099
Where: src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.Dynamic.cs:73
Observed: The NT51950 cascade TP reference passes Base classification in the optd3 host log, then CtrlRamPhysicalEnvelopeTests.cs:69 sums zero bytes for the canonical Diff region instead of 5120. The projection creates physical geometry separately from the admitted resolved metadata map. MemoryLayoutProjector.cs:71 retains the former, while the test reads the latter and compares region instances.
Expected: One admitted canonical region instance shared by physical geometry, access chains and resolved-map consumers, as with V2.
Evidence: SameDynamicGeometry already compares region identity, parent, owner, kind, range, write constraint and alignment before context construction. IcPhysicalMapCompilationContext retains both Geometry and ResolvedMap. RetainCanonicalRegions already reuses the supplied geometry for access chains.
Owner: primary icclass agent, feature/1.3.0/ic-class
Resolution: Local one-line correction adopts physicalFacts.ImageMap.Geometry after the existing equality guard. Plan, bytes, ranges, processor authority and support declarations are unchanged. No dotnet execution was authorized; the existing failing physical-envelope regression and host review remain required before closure.
