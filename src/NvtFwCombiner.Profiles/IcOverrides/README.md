# User IC overrides and partial reload

This is an unselected migration seam for the owner's 2026-11-28 decisions.
Production must not select it yet. Delete the isolation architecture test only
when Application owns an approved user-folder lifecycle and the report/output
path consumes provenance without granting built-in support or Golden evidence.

## Ownership and admission

Base: `bba9b214c`, branch `feature/1.3.0/ic-override`. Risk: R2 source/admission
contract, with the schema path retaining its existing integration gate.
Implementation owner: primary agent. Independent review and compilation belong
to the integrating host for this lane; no nested review or local dotnet run.

- Reuse `IcDocument`, `RestrictedYamlReader`, `IcFileIdIndex`,
  `IcSchemaValidator`, `HexRangeParser`, binders and link/range checks.
- Extend `IcFileTreeLoader` in new partial files for source snapshots,
  dependency projection and affected-IC rebinding. Do not fork the compiler.
- Reuse fmt's `ic_files_refs.json` reference vocabulary and H3 algorithm.
  The runtime consumes generated built-in IC-unit hashes; it does not hash text.
- Reuse Application `ILocalFileStore`, `ISelectedFileContentInspector` and
  `FileStamp`, and Infrastructure `LocalFileIdentity` when wiring later.
  No IO or change-notification port is necessary for this pure seam.
- Reject duplicate watcher, file-identity, execution or support owners.

## Contract

`IcTreeReloader.Create` receives packed built-in text, user-folder text, and
formatter-produced built-in H3 stamps keyed by stable IC id. A same-path user
source shadows a packed source. A user cannot supply schemas or built-in
overrides. A changed/deleted user file is a single atomic batch; any invalid
content returns the identical last-good snapshot and located typed issues.

`Recompute` parses changed files, updates dependency edges, and rebinds the
union of old/new affected IC files. Unaffected units keep object identity.
References, rather than filenames, select dependency users. Removing a user
shadow restores the built-in text. Removing a required file fails closed.

Overrides name IC/layout plus optional region, field or setting ids. Only the
scalar properties explicitly listed in `override.schema.json` are allowed.
They cannot change ids or integrity declarations, replace whole objects/rules/regions,
or use patterns.
Setting defaults resolve through the selected layout's plan bindings; ambiguous
or shared-plan targets fail closed rather than changing another layout.
Existing fields only: introducing an optional field requires a user source edit.
After scalar replacement the original schemas, binders and link/range checks
admit the result. Ranges keep their declared address space and half-open bounds.

Each stable IC id has a scoped effective catalog, including multi-id source files.
Unreferenced rules and invocations are not carried into an IC unit.

Every entry requires a nonblank reason. Each applied entry produces a report with its complete
target id, old typed scalar, new typed scalar, reason and override source.
Provenance identifies user source paths and each overridden value. It grants
no support or Golden claim, including when a user shadow has identical text.

The override `base` list is H6: one generated H3 per targeted IC. A mismatched
base gives a typed `BaseChanged` notice; no entry in that override file applies.
Confirmation is an explicit fmt operation against the new built-in root,
followed by reload. Merely seeing the notice never confirms it.

Version dispatch precedes override schema validation. V1 is the only accepted
version. Future readers must migrate vN to vN+1 explicitly and validate each
step; missing, older unsupported, or future versions are never guessed.

The new schema belongs beside the existing IC schemas. Schema files are not
lock source entries, so neither the existing lock nor a manifest changes.

## Formatter

The built-in tree must already pass its own fmt/lock check. To initialize H6 in
an existing user folder, run:

```powershell
python scripts/ic_files.py fmt-overrides --root <user-folder> --built-in-root profiles/ic-files
```

`--check` never writes. A changed nonempty H6 stamp is refused unless the same
command includes `--confirm-base-changes`. This explicit operation confirms the
new base; no runtime boolean or notice acknowledgement bypasses the stamp.
Only user `overrides/*.yaml` / `*.yml` files are published, atomically after all
files validate. Packed sources, schemas, the built-in lock and user source files
are read-only to this formatter command. IC semantic ids/types are checked again
by the runtime when the resulting file is loaded.
