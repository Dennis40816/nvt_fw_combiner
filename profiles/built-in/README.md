# Built-in Runtime Catalogs

Firmware declarations and rule bindings are owned by [the IC source tree](../ic-files/).
The embedded IC receipt is described in [ADR 0088](../../docs/adr/0088-embedded-ic-file-receipt.md).

This directory retains only the two shared runtime catalogs:

- [`ctrlram-postbuild-v2/catalog.json`](ctrlram-postbuild-v2/catalog.json)
- [`ctrlram-postbuild-v2/flash-map.json`](ctrlram-postbuild-v2/flash-map.json)

The former V2 composition bundles, package trust index, generated prebuilt catalog,
and materializer have been retired. The two runtime JSON files retain their
existing declarations and are included in the closed package inventory.
