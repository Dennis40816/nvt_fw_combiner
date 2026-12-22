# BUG-20261210-ctrlram-invalid-definition-reported-as-base-length: A rejected built-in CtrlRAM definition is reported as a Base length error

Status: open
Severity: P2
Found: 2026-12-10, Claude Sonnet 5.5 (PC-NFC), while checking an independent review of #852, at feature/1.3.0/review-1210-fixes@db1a4792e
Where: `src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.V2.cs:19-29` (catch in `ReadCtrlRamRoute`), consumed at `BuiltInCtrlRamAuthoringAdapter.Context.cs:301-312`
Observed: `ReadCtrlRamRoute` catches every `InvalidDataException` and returns an `InputAddressSpaceLengthMismatch` issue on the Base slot. `CanonicalDynamicRouteInventory.ResolveCtrlRamIdentity` throws the same exception type through `InvalidDefinition` (`CanonicalDynamicRouteInventory.cs:168-176`) when the built-in map variants have issues. The Context code then turns that issue into a Base finding with a Hex range. A broken built-in definition therefore tells the user that a valid Base file has the wrong length.
Expected: A rejected built-in definition is reported as a definition or support error, not as a problem with the user's Base file.
Evidence: Code reading on trunk db1a4792e. Not reproduced: no test makes `GetMapVariants` return issues.
Owner: PC-NFC, feature/1.3.0/review-1210-fixes
Resolution: Not fixed in this branch. Separate the length failure from the definition failure, for example with a dedicated exception or issue code, and add a test with a rejected definition.
