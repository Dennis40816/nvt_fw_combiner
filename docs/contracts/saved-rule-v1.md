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
  Execution additionally requires an imported `.py`/`.ps1` filename, lowercase
  `sha256` (64 hex digits), and `language` (`python` or `powershell`).
  Optional `phase` is `pre` or `post`; `timeout` is an integer from 1 through
  600 seconds (default 60). A pre script must explicitly name its `input`
  slot; a post script must not name one.

Within `steps`, an omitted script phase is **pre when a later built-in
mapping/action remains**, otherwise post. The `pre` and `post` collections
supply their respective default phases. Explicit `phase` overrides placement.
All pre scripts run in declaration order before the complete compiled mapping
stage; all post scripts run after that stage. Interleaving does not create
another mapping executor.

Optional root `skip-global-scripts` is an ordered sequence of exact
`{ name, sha256 }` identities. Duplicate pairs, unknown properties and malformed
digests are refused. Skips are user-rule-only and never grant execution.
A changed global digest is a different identity and does not inherit an old skip.

These are additive fields in unreleased v1, so the migration registry remains
at version 1. The permanent original v1 fixture is unchanged. Older script
references remain readable/editable; execution refuses missing hash, language
or a required input slot with a typed reason rather than guessing them.

Built-in steps may carry an optional `id`. All other fields and step kinds
are refused. Endpoints must name `space` and `region`, with optional hexadecimal
`offset` and `length`. They refer to the canonical region's address space and
half-open range `[start, endExclusive)`. Absolute unowned endpoints are not
part of this version. Scalar values retain string/integer/boolean distinctions;
null values and duplicate ids/keys are refused.

Only a caller-established `UserRule` scope may admit a script in any of the
three phases. A document cannot declare its own authority. This contract
parses script references only. The step editor projects them as
[script steps](ui-ports-v1.md) through `SavedRuleScriptProjection`.
Editing a reference grants no consent or authority to run it. The
[user-script sequence](../user-scripts/README.md) remains separate from file editing.

For pre, post and global scripts, the host independently audits the complete
work difference. A changed byte outside the declared writable union within
`work:[0, min(originalLength, resultLength))` refuses the result with
`OutputMutationNotAllowed` (owner decision of 2026-12-04). No reusable bytes or
published output are delivered and later scripts do not run. Both lengths,
hashes, exact changed/outside ranges, warnings and notes remain in the audit.
The length rule is unchanged and still open: longer, shorter and empty results
retain their existing warning/delivery behavior in every phase, including
global. Appended/removed tails alone do not cause refusal; simultaneous outside
writes within the common length do. This adds no schema field or length rule.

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

The writer returns text only. The staged `ISavedRuleFileService` is implemented
by the existing `SavedRuleDocumentLifecycleUseCase`. Its v1 constructor uses
`ISavedRuleFileCodec`; the Infrastructure codec projects the canonical reader
and writer without adding a second grammar or binding policy. The existing
v2 constructor and `ISavedRuleDocumentIdentityReader` remain for legacy callers
until the approved switch. This folder must never become another executor.

## File lifecycle and storage

The file service provides Create, Open, Validate, Edit, Save, Save As, Reload and
Close. Results carry a typed `SavedRuleFileStatus`. Successful Open returns an
immutable canonical document, its raw on-disk SHA-256 revision, migration notice
(`None` for current v1) and located diagnostics. Validation admits document
syntax and declared values; it does not bind IC resources or grant execution
support. Binding continues through `SavedRuleBinder` and `SavedRuleIdHistory`.

Files are strict UTF-8 without BOM. Saving emits the writer's canonical text:
LF separators and exactly one final LF. Reads and writes are limited to 1 MiB;
oversized, invalid-encoding, unsafe-path and filesystem failures are typed
refusals. An input without canonical whitespace can be opened and normalized on
save. The opened raw-byte revision is distinct from canonical content: comments,
line ending edits or other byte changes on disk still cause a conflict. Dirty
state compares the current and baseline canonical text, so undo to the same
content clears it. New documents have no saved baseline and need Save As.

Save preserves the opened logical rule id. Save As changes the location and
also preserves that id and all declared history references. It does not create
an alias from a filename or hash, retire an id, or infer a new identity. Logical
renames and removals require explicit host-maintained `SavedRuleIdHistory`
records under the identity contract above; the file service cannot invent them.
Reload and Close require an explicit discard choice when canonical content is
dirty. A failed operation does not mutate the caller's immutable session.

`ISavedRuleFileStorage` extends `ISavedRuleDocumentStorage` and its sole adapter
remains `SavedRuleDocumentStorage`. It uses the existing configured authoring
and immutable Catalog roots, `FileSystemPathGuard`, `RegularFileGuard`, shared
Windows component/device-name rules, and `AtomicFileWriteScope`. Links, reparse
points, device names and paths outside configured authority are refused.
Catalog files may be opened but never replaced. Shared reads permit another
editor to retain a read/write handle; an observation that changes length or
write timestamp while being read is refused. Supported Windows path length
also reserves room for the writer's same-directory staging and lease names.

Save compares the opened raw content hash before staging and again at the
replace boundary. A changed file returns `ChangedOnDisk`; a deleted file
returns `DeletedOnDisk`. Save As starts with an expected absent destination;
an existing destination returns `AlreadyExists`. Each conflict supplies the
observed revision. The caller may reload, choose another path, or explicitly
retry with that revision. That choice authorizes only those observed bytes
(or explicit absence); another change requires another choice. No unconditional
overwrite option exists. Invalid UTF-8 on a conflict target does not prevent
raw-byte revision comparison.

The adapter serializes its v1 compare/stage/commit operations across service
instances in the same process. It stages in the destination folder, flushes,
rechecks the expected revision, checks cancellation and publishes through the
existing atomic writer. A cancellation observed before replace preserves the
old file and removes staging. No post-commit file read is required to issue the
precomputed receipt. Atomic rename provides complete old-or-new file contents;
the revision checks are optimistic concurrency, not an operating-system
compare-and-swap against arbitrary external writers. External programs that
replace the path after the final check are outside the in-process serialization.

Access denied, disk full, path too long, missing directory, invalid path,
encoding/size failures, cancellation and other IO failures have distinct typed
results. Legacy Saved Composition Rule JSON v1/v2 (and the old `schemaVersion`
vocabulary) return `RebuildRequired` with a rebuild notice. Open never rewrites
them. A newer new-format `schema-version` returns `NewerSchemaVersion`; it is
never treated as a legacy document or downgraded.

No production composition root registers the v1 file service yet. At the
approved switch, replace the staging registration guards with actual GUI/CLI
route tests, remove the old v2 identity/lifecycle constructor once its last
caller migrates, and remove legacy CLI readers only after their existing
inspection/execution callers switch. The shared lifecycle, storage, guards,
canonical reader/writer and atomic mechanism remain the single owners.
