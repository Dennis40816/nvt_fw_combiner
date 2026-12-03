# BUG-20261201-ic-int-source-hotspot: IC source exceeds the unregistered type entry limit

Status: fixing
Severity: P2
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.cs
Observed: Structure validation reports the IC source at 2741 nonblank lines, above the 2000-line entry limit.
Expected: Extract a cohesive responsibility without enrolling or raising a baseline.
Evidence: The source and hotspot already exist in a450b0195. The local source census measures 1852 lines after extraction and 968 in IcBuiltInFirmwareRouteCompilation.
Owner: IC integration host
Resolution: Moved dynamic execution compilation, retaining eight typed source entry points and the same four semantic compiler authorities. Five original seam paths retain their bodies under the extracted type; capture caller paths and architecture expectations stay unchanged. A normalized comparison found all 23 moved blocks unchanged. Host build, architecture and route tests remain pending.
