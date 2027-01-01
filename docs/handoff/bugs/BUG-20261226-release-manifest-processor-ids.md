# BUG-20261226-release-manifest-processor-ids: Release manifest omits four embedded processors

Status: fixed
Severity: P2
Found: 2026-12-26, Codex (GPT-6), during release inventory review at feature/1.3.x/manifest-processor-ids@e97f78cde172
Where: scripts/package.ps1:1345
Observed: The manifest omits both NT51925 postbuild processors and both AB Merge processors.
Expected: Include the processor ID of every embedded external invocation, next to the bundled CRC Worker, under the transform rule in docs/contracts/release-manifest-v1.md:160.
Evidence: profiles/ic-files/tools/legacy-combiner.yaml and ExternalCombinerInvocationCatalog.All.
Owner: Codex, feature/1.3.x/manifest-processor-ids
Resolution: Add the four IDs and keep the CRC Worker ID. test_approved_processor_ids_cover_the_crc_worker_and_every_ic_invocation in tests/scripts/test_release_manifest_compatibility.py compares the packaged list with the embedded IC files. It passed locally on 2026-12-26 and fails when one ID is removed.
