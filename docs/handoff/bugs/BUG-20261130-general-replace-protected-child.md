# BUG-20261130-general-replace-protected-child: Parent targets bypass protected children

Status: open
Severity: P1
Found: 2026-11-30, Codex, during nfc-gr-protect at feature/1.3.0/gr-protect@7aa4a9edb2f5b7e6b796d23f8bf64e67055b8a5a
Where: src/NvtFwCombiner.Domain/Composition/CompiledRegionAccessContract.ReadOnly.cs:49
Observed: The containing chain and containing profile rules omit protected children overlapped by a larger target. An explicit root grant admits [0,2) across a Forbidden [1,2) child. GetReadOnlyRanges can also suppress the child because the writable parent candidate covers it.
Expected: General explicit mappings reject protected ranges, per docs/architecture/experience-and-access-policy.md and ADR 0005.
Evidence: Static production call-path inspection; new ProtectedChildren partial tests at the runtime General Replace compiler, contract, and built-in catalog. No C# build or test was executed under the lane's host-only test restriction.
Owner: nfc-gr-protect; firmware-owner decision required
Resolution: Unresolved. A blanket shared overlap rejection also denies the existing NT51919/NT51929/NT51932 AB copy-dp-ab-image seed over Forbidden DP children. The lane stopped without changing production code or adding exceptions. The other nine inventoried map variants have source-envelope seed authority and must be distinguished from the three confirmed conflicting AB routes. Host must run the regressions and decide the authoring-versus-seed authority before implementation resumes.
