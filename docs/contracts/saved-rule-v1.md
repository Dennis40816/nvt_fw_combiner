# Saved Rule YAML format v1

Status: Staged contract implementing the owner decisions of 2026-11-27 and
2026-11-28. The executable vocabulary is [saved-rule-v1.schema.json](saved-rule-v1.schema.json).
No production root selects this format yet. The current legacy
[Saved Composition Rule v2](saved-composition-rule-v2.md) remains the production
contract until the explicit switch; its JSON v1/v2 files are not migrated into
this new format.

## Identity and document shape

`schema-version` is a required positive integer, initially `1`. `rule` is the
Saved Rule's stable logical id. `ic` names a declared IC id, `layout` names a
layout within that IC, and optional `base` names a built-in rule id with an
explicit binding for that IC and layout. These values never name a source
filename or a content digest. All identifier matching is ordinal and case
sensitive.

`settings` is an optional sequence of `{ id, value }` records. Its default is
an empty sequence. The id resolves to a setting on the applicable bound base
plan. Without `base`, the binder considers applicable plans and refuses
ambiguous setting declarations. The existing IC setting owner validates each
supplied scalar value; absent settings, defaults and variant selection remain
the compiler's responsibility.

`inputs` is a required sequence of `{ id, file }` records. The id must exist in
the selected layout. `file` is an opaque future host reference. Neither parser
nor binder opens it, resolves paths or establishes that input bytes exist.
Missing runtime input bytes and required-input completeness remain execution
admission concerns.

`pre`, `steps` and `post` are required ordered sequences. The built-in syntax
uses the existing IC declaration vocabulary:

- `fill`: `to`, `fill`, `overlap`.
- `patch`: `to`, `scalar`, `encoding`, `overlap`.
- `transform`: `from`, `to`, `addend`, `encoding`, `overlap`.
- `integrity`: `run`, naming an invocation declared by the selected layout's
  integrity records and present in the admitted catalog. The IC declaration
  determines CRC/header behavior; a Saved Rule cannot invent an algorithm.
- `script`: `name` and `parameters` (a sequence of `{ id, value }` records).
  A name is a logical reference using letters, digits, dots, underscores and
  hyphens, starting with a letter or digit. It cannot carry a path or command.

Built-in steps may carry an optional `id`. All other fields and step kinds
are refused. Endpoints must name `space` and `region`, with optional hexadecimal
`offset` and `length`. They refer to the canonical region's address space and
half-open range `[start, endExclusive)`. Absolute unowned endpoints are not
part of this version. Scalar values retain string/integer/boolean distinctions;
null values and duplicate ids/keys are refused.

Only a caller-established `UserRule` scope may admit a script in any of the
three phases. A document cannot declare its own authority. This contract
parses script references only; it provides no script registry, protocol,
permissions, executable lookup or execution implementation.

## History, content changes and diagnostics

The immutable history index accepts explicit, kind-scoped IC/rule aliases and
deprecation records from the host. It follows alias chains, rejects cycles,
duplicate records and shadowing of live ids, and returns `DeprecatedId` with
the recorded reason when no replacement exists. A dangling replacement has the
same typed missing-reference error as any unresolved id. Merely renaming an IC
source file leaves its declared IC identity unchanged. Existing IC schemas'
untyped local aliases must not be guessed to be global IC/rule aliases. The
future host must retain historical records when removing or renaming ids.

Optional `content-hash` is a lowercase SHA-256 digest recorded for change
detection of the IC source snapshot. The host supplies observed digests keyed
by resolved IC id from the same snapshot as the catalog. A mismatch returns
`ContentHashChanged`, and an unavailable observation returns
`ContentHashUnavailable`; both are notices. A digest never resolves an id,
replaces a missing id, grants trust or blocks binding by itself. This lane
does not define a second hashing or source-storage service.

Loader diagnostics have three classes. `Notice` is informational. `Block`
preserves recoverable canonical layout partition diagnostics; its severity is
warning for user rules and error for built-in scope. `NoOutput` remains an error
in either scope: malformed/unknown fields, unavailable identities, invalid
ranges, undeclared processing, unknown integrity or unauthorized script scope
cannot be repaired by downgrading their severity. This is a loader-local
classification, not a change to current production execution policy.

Binding success establishes only syntax and reference resolution. It is not
firmware support, compilation, input admission or proof that output can be
made. The existing compiler remains responsible for encoding, operation order,
overlap, access, processor write ranges, input bytes and execution capability.

## Compatibility and canonical output

The migration registry retains every adjacent `vN -> vN+1` step from this
format's v1. It checks the complete registry even when reading a latest-version
file and rejects missing, duplicate or version-skipping steps. A newer file
has a typed `NewerSchemaVersion` failure; a missing version is never inferred.
The permanent `SavedRuleV1Fixture.Text` test witness must load after every
future schema bump. Future steps must preserve its meaning, validate the older
vocabulary before transforming it and update the current schema admission.

The writer emits the restricted YAML subset supported by the existing reader:
double-quoted strings, standalone sequence dashes, two-space indentation, LF,
no BOM and one final newline. Root and step fields have a fixed order. Settings,
inputs and script parameters use ordinal id order; execution phase and step
order are preserved. Writing and reading canonical output is byte stable.

The writer returns text only. Save, Save As, changed-on-disk handling and atomic
writes retain the existing Application lifecycle and `ISavedRuleDocumentStorage`
owners. The future switch must adapt the current v2 identity-reader integration
through those owners and replace the staging architecture guard with actual
production integration tests. This folder must never become another executor.
