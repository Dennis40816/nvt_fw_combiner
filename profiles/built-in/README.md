# Built-in Runtime Catalogs

Firmware declarations and rule bindings are owned by [the IC source tree](../ic-files/).
The embedded IC receipt is described in [ADR 0088](../../docs/adr/0088-embedded-ic-file-receipt.md).

The CtrlRAM postbuild catalog is embedded with the IC tree. Its
[`disclosure-postbuild.document-json`](../ic-files/ic/nt51950.yaml) value is
UTF-8 JSON whose SHA-256 is recorded in `source-content-hash`.

Only [`ctrlram-postbuild-v2/flash-map.json`](ctrlram-postbuild-v2/flash-map.json)
ships as a separate file in the closed built-in profile inventory.
The former V2 composition bundles, package trust index, generated prebuilt catalog,
and materializer have been retired.
