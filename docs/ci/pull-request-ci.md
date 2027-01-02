# Pull Request CI

The executable workflow is [`.github/workflows/ci.yml`](../../.github/workflows/ci.yml). Every external action is pinned to a reviewed full commit SHA.

## Required public checks

1. **`policy / polytail`** validates repository structure, forbidden tracked
   files, schemas, Markdown links, layered AGENTS, the exact skill inventory,
   skill frontmatter and Codex invocation metadata, immutable reference hashes,
   frozen evidence pins,
   action pins, version/license consistency, dependency direction, and
   canonical architecture fields.
2. **`python-worker / verify`** runs Ruff format/check, Pyright strict, Pylint, pytest, branch coverage, protocol/process tests, plus the structure gate.
3. **`dotnet / build-test`** validates the PR scope decision or gives the stable final verdict over one complete
   Release-build producer and 17 closed test shards: 13 Bootstrap parts,
   three UiSmoke parts, and the other projects in `core`. The two comparison
   invariants run with group 6. Bootstrap and UiSmoke use
   a [verified partition](../adr/0079-test-architecture.md#amendment-2026-12-05-ci-bootstrap-partition):
   together their parts must run every discovered test exactly once, including
   theory multiplicity. The amendment lists every shard and changed hosted
   producer check name; the three required aggregate check names stay stable. The
   nvt-testdata mirror job runs the same shard list. The canonical
   verifier validates the exact eight-project/TRX/coverage manifest, reconciles
   every execution with compiled test discovery and the declared platform skips,
   and requires complete GoldenRegression execution, coverage policy, and
   CtrlRAM fixture evidence before the check passes. Test totals and the
   GoldenRegression summary come from the validated execution evidence. The
   [failure-evidence contract](#failure-evidence-and-in-job-retry) defines the
   bounded failed-FQN retry and mandatory flaky bug-record gate.

Private firmware golden regression remains an approved-runner gate once private vectors exist. It must publish reports/hashes only, never firmware payloads.

## Changed-path scope

The short Windows `scope / changed paths` job runs
`python scripts/ci_scope.py --output artifacts/ci-scope/scope.json`.
`RULES` in that script is the sole ordered classification table. It follows the
existing executable CI shard-table convention rather than introducing a public
contract or changing the release evidence format. First matching rule wins;
the scopes of all changed paths are combined. In a PR, an empty diff or an
unknown path requires everything except for the deferred mirror below. A non-PR
event requires everything, including the mirror. Pushes to all existing branches
still run everything. Existing draft-PR conditions are unchanged.

The classifier (`scripts/ci_scope.py`), `.github/workflows/ci.yml` and
`scripts/verify.py` all come from the PR head.
A PR that edits any of these files runs the full CI, except for the deferred
mirror below.

### Deferred mirror until the 1.3.0 release

Owner decision C (2026-12-10) runs the 17 nvt-testdata mirror jobs after merge
only, until NFC 1.3.0 is released (first planned for 2026-12-18). Until then a PR runs the mirror
only when it changes the test-data pointer (`testdata`), `.gitmodules`,
`scripts/testdata_mirror_check.py` or `.github/actions/checkout-testdata/**`.
For those changes the mirror is the only check of the pinned test data. Every
push to `main` and to the version branches still runs the mirror, so each merge
into `1.3.0` and each release candidate keeps it. The workflow is unchanged.
`MIRROR_ON_PULL_REQUESTS` in `scripts/ci_scope.py` holds the switch; the
ordered `RULES` table keeps the restored mirror routes.

A red mirror after a merge is fixed or reverted at once. Commander checks the
latest `ci` push run on `1.3.0` for mirror failures and reports them.

To restore per-PR mirror coverage after the release, revert the change that
added `MIRROR_ON_PULL_REQUESTS`. A manual restore sets it to `True` and also
restores the mirror counts in the table below and the expectations in
`tests/scripts/test_ci_scope.py`: the deferred-mirror test and the job counts.

The classifier reuses the authority check's read-only Git reader and glob
matcher. It compares the merge base of the event base/head to the exact head,
including both sides of renames/copies, deletions and submodule pointers.
`diffDigest` is SHA-256 of Git's NUL-delimited raw diff with full blob IDs,
rename detection disabled, external diff/text conversion disabled and submodule
changes included. Together with `baseSha` and `headSha`, this binds the decision
to the exact inputs, not just a list of filenames.

The outputs `dotnet`, `mirror` and `python` gate producers only. All current
rules require Python repository policy. Both required aggregators retain
`always()` and the existing draft condition. They download the exact scope
artifact named by the successful scope job (including its producer attempt),
and recompute the decision from their checkout and runner event. Missing,
malformed, stale or altered scope evidence fails. The worker also requires
every repository-script shard to succeed before it runs worker verification.

When recomputation explicitly says `dotnet: false`, `--ci-dotnet-finalize`
requires both producer results to be exactly `skipped`, then writes the head SHA,
diff digest and an explicit statement that this PR does not require .NET
evidence. It claims no build/test/coverage pass. Failed, cancelled, missing or
unexpectedly executed producers cannot use this branch. When .NET is required,
the existing complete evidence, download, provenance, discovery, Golden and
coverage gates apply unchanged. Without a scope file the finalizer retains its
original complete-evidence behavior, including for release consumers.

The reader guard in `tests/scripts/test_ci_scope_readers.py` scans C# source
under `src` and `tests`, including literal path components and dynamic filename
tails. A repository input classified without .NET fails the guard. The current
code reads more than the original slimming draft listed: architecture tests
count every docs Markdown file, `CatalogProbeCopy` copies the scripts tree,
and .NET schema tests read Python fixture files. Therefore the conservative
table retains both .NET and mirror for `docs/**` and `scripts/**`, since the
mirror executes the same test shards against private test data. README, SPEC,
CHANGELOG, root AGENTS and `tests/scripts/fixtures/**` retain plain .NET.
Only Python files under `tests/scripts/**/*.py` and non-CI workflows can skip
both .NET and mirror work; non-Python files under `tests/scripts/**` require
everything unless the unchanged fixtures rule applies. The reader guard also
checks that docs and scripts inputs retain mirror coverage.

For non-draft PRs, counts below mean executed jobs, excluding skipped matrix
entries. They include the new scope job; the previous full workflow had 42.
The counts apply while the mirror is deferred. After restoration, every row
whose table route keeps the mirror runs 43 jobs again.

| Example change | .NET | Mirror | Executed jobs |
| --- | --- | --- | --- |
| Documentation only (`docs/ci/pull-request-ci.md`) | yes | deferred | 26 |
| Ordinary script (`scripts/example.py`) | yes | deferred | 26 |
| Root prose (`README.md`) or script fixture | yes | no | 26 |
| Other workflow (`release.yml`) or Python test only | no | no | 8 |
| Product source (`src/**`) | yes | deferred | 26 |
| CI workflow or unknown path | yes | deferred | 26 |
| Test-data pointer or mirror checker | yes | yes | 43 |

The three required public check names are unchanged. Workflow publication needs
the owner's approved workflow-write push route; the ordinary App push route
does not include workflow-write permission. Local preparation does not prove
hosted execution.

## Security rules

- Default permission is `contents: read`.
- Checkout credentials are not persisted.
- `pull_request_target` is forbidden.
- Pull-request jobs receive no release/signing secrets.
- Action references use full 40-character SHAs; mutable tags are rejected by repository validation.
- The Polytail semantic review remains required in the PR record in addition to deterministic CI checks.
- Producer artifacts contain short-lived logs/TRX/coverage and the bounded CI
  blame-hang diagnostics specified below (decisions 191 and 193). The finalizer
  rejects missing, failed, duplicate, unknown, wrong-SHA, wrong-SDK,
  path-escaping, symlinked, hash-mismatched, counter-drifted, or extra evidence.
  Producers publish from a clean allowlisted staging root, and the finalizer
  preserves each artifact name/root until ownership and collision checks pass.
  The job log and the artifacts are public. Every run replaces each
  `attempt.log` with the line `Test output scrubbed.` and removes `RunInfos` and
  captured test output from each TRX. The first run of a workflow run also
  removes every failure message and stack trace. Its job log and step summary
  name each failed test method with its exception type or assertion, and say
  that a re-run prints the messages. A re-run (`GITHUB_RUN_ATTEMPT` above 1, with
  no manual switch) keeps only each result's `ErrorInfo` (failure message and
  stack trace) in the TRX and prints it. Byte lists, separated byte runs and hex
  strings of 32 digits or more are removed from that text, hashes included, so
  firmware content and Golden bytes are not published.
  That filter works on text shapes: it cannot recognize a single compared value
  or another encoding, so Golden assertions must not print bytes themselves. An
  intermittent failure may pass on the re-run, and its message is then not
  available from CI. A producer publishes no TRX it cannot parse. This replaces
  the output part of owner decisions 41 and 243.
  A failed test shard still uploads each failed project's discovery list and
  cleaned TRX, and its coverage pair only
  after the same pairing and path normalization as passing evidence; coverage
  that fails them, and files outside the diagnostic allowlist, stay out. The shard's failed-test
  report in the job log and the step summary names the failed test methods (from
  the TRX, without theory arguments or messages) and gives a fixed reason for any
  omitted evidence. When hang or crash evidence refuses a retry, the report names
  the methods that the sequence files mark `Completed="False"`, again without
  arguments, display names, paths or messages. The raw omission diagnostic, which
  can hold runner or source paths, goes to `shard.log`, an allowlisted public artifact, not a
  confidential location. Two existing channels can still put raw exception
  text in the job log: the shard's combined failure message for a failed
  project (for example its failed command line) and the stderr line printed
  when the step summary cannot be written. Each producer names its artifact
  with the run attempt (`-attempt-<n>`) and records the run id and attempt in
  its manifest; the finalizer requires a complete download of every attempt
  and verifies each producer's newest one, so producers that "Re-run failed
  jobs" did not re-run keep their earlier evidence. This is pending
  verification by a real re-run. Until then, re-run failed jobs only to read
  their failure messages, and take merge evidence from a new workflow run.
  Coverage paths are normalized to verified repository-relative identities
  before hashing so the finalizer never trusts runner roots;
  missing, outside, ambiguous, or normalization-colliding identities fail at
  the producer.

## Failure evidence and in-job retry

Revised 2026-09-29 by owner decisions 191 and 193 in the
[1.1.12 board](../handoff/1.1.12.md), amending
[ADR 0079 item 8](../adr/0079-test-architecture.md#8-stability-rules).
This is the active CI failure-evidence contract. The release-workflow cleanup
design is a dated dependency record, not a second owner. Implementation remains
in `scripts/verify.py`: `--ci-dotnet-test-shard` and `--ci-dotnet-finalize`.
Workflow YAML, local `--all` and release Golden verification gain no retry path.
Decision 193 additionally requires zero flaky tests in release source CI, enforced
by `scripts/release_promotion_policy.py` and the
[release contract](release-package.md#source-ci-zero-flaky-gate).

### Selection and verdict

1. Each project builds once per shard, discovers its tests, then executes with
   coverage. A Bootstrap shard lists tests three times: the complete names, the
   complete fully qualified names, and its declared partition filter. It
   executes only that filter. Each UiSmoke shard uses the same three-part
   declaration and exact checker as the local collector: it discovers all real
   display/FQN pairs before executing its own part, uploads its own pair and the
   complete pair, and the finalizer repeats the proof across producers.
   Other projects list tests once and execute unfiltered. Empty or invalid discovery fails before execution. Every approved
   skip must exist in the complete discovery. A build or discovery failure is
   not retried: it does not identify a complete set of failed tests.
2. One job-local retry is allowed only after VSTest exits 1 and a complete,
   non-aborted TRX, unchanged assembly snapshot, full discovery reconciliation,
   admitted skips and normalized coverage pair validate. `Failed` test outcomes
   alone do not authorize retrying a test-platform error, hang or crash.
   xUnit's `RunInfo outcome="Error"` notification is allowed only when it has
   the exact timestamped `[xUnit.net ...] <case identity> [FAIL]` form and names
   an actually failed TRX case. Unknown Error diagnostics and nonzero terminal
   error/abort/timeout counters fail closed; diagnostic severity alone does not
   distinguish assertion failures from platform failures.
3. The filter ORs exact `FullyQualifiedName=<class>.<method>` equalities from
   unique TRX `TestMethod` definitions of failed tests. Display names are not
   interpolated into filters. Unsupported filter syntax, missing/ambiguous
   metadata and identity disagreement fail closed. VSTest filters methods: all
   theory rows sharing a failed FQN are selected, including passing sibling rows.
   Only definitions belonging to failed FQNs (including their passing theory rows)
   require retry metadata validation; unrelated passing definitions do not veto
   selection. No other method is rerun. At most 20 distinct FQNs may be retried;
   more fails with `too many failures for a flaky retry`, without attempt 2.
   Retry evidence must contain exactly those original
   case identities, with no additional, missing, skipped or failed rows.
4. A validated passing retry makes the project/shard successful, with each
   recovered FQN recorded as flaky. A second failure, nonzero retry exit, host
   error, timeout, hang/crash attachment, malformed evidence or snapshot drift
   fails the shard; there is no third attempt. Other ordinary project failures
   still allow later projects to run. Runner timeout/cancellation still stops
   the runner through the existing process owner.
5. The finalizer independently checks both attempts and recomputes the flaky
   list before admitting a successful shard. Effective counters count each
   originally discovered case once, replacing a failed initial outcome only
   with its validated passing retry. `NvtFwCombiner.GoldenRegression.Tests` is
   always excluded from retry: any initial failure fails the shard and finalizer.
   Its totals remain first-attempt execution counters. Coverage policy uses the
   first complete run's paired reports only; attempt 2 has **no Coverlet collector
   or instrumentation**. An instrumentation-dependent failure may therefore be
   labelled flaky, not fixed; the bug gate still applies and release is blocked.
   Its smaller selection cannot replace or inflate the full-run denominator.
6. Retry admission uses a monotonic 25-minute budget from the shard verifier's
   entry (including restore/build/discovery and preceding projects), reserving
   five minutes of the 30-minute job for external setup, cleanup and upload.
   Any active verifier lane deadline further reduces that budget. Less than
   420 seconds remaining (five-minute inactivity timer plus two-minute margin)
   refuses retry with `insufficient shard time for a flaky retry: requires 5
   minutes plus 2 minutes margin`. The original failure stays failed. This is
   admission protection, not a per-test deadline or a guarantee when external
   setup exceeds the reserved time or concurrent tests keep resetting the timer.

### Attempt and artifact contract

Schema version 4 retains run id, workflow `runAttempt`, source SHA, SDK,
producer platform, project inventory and the exact `files` SHA-256 map.
Workflow-attempt artifact names and latest-producer selection are unchanged.
Version 3 manifests are rejected by the version-4 finalizer; producers and
finalizer must run the same candidate contract. Job-local retry does not resolve
the pending real-workflow-re-run gate described above.

Each project writes under `shards/<shard>/results/<project>/attempt-1/`:
`discovered-tests.txt`, cleaned `test-results.trx`, the fixed-line
`attempt.log`, and its normalized JSON/Cobertura pair. A retry writes a distinct
`attempt-2/` containing its own cleaned `test-results.trx` and `attempt.log`. Both attempts are kept even when
the retry fails. Build, restore, SDK and cleanup diagnostics stay in `shard.log`.

The project row retains its initial counters and `discovery`, `trx`,
`coverageJson`, `coverageCobertura`, `testAssemblySha256` and `relativePath`.
It adds `attemptLog` and `retry`. `retry` is `null` without a retry, or the exact
object `{ "filter": "FullyQualifiedName=...", "trx": ".../attempt-2/test-results.trx",
"log": ".../attempt-2/attempt.log" }`. The shard adds `flakyTests`, an ordered
array of `{ "project": "tests/...csproj", "fullyQualifiedName": "Namespace.Type.Method" }`,
in project order and sorted FQN order within each project. An empty array means
no admitted recovered test. Failed projects may lack an admitted project row;
their available evidence remains in `files` and their diagnostics in the summary.

Successful aggregation rejects altered filters, counters, flaky lists, missing
attempt logs/TRX, unexpected files, invalid hashes, path escapes, duplicate
ownership and non-regular entries. A successful artifact never contains hang
attachments. The existing always-upload step carries both attempts in the same
producer artifact with three-day retention. No workflow, permission or separate
artifact channel is required.

### Hang diagnostics

Every CI test execution enables VSTest's
`--Blame:CollectHangDump;TestTimeout=5m;HangDumpType=None`. `CollectHangDump`
activates hang detection; `HangDumpType=None` disables memory-dump collection.
A detected hang ends the host and fails the project without retry. Available
sequence, TRX and attempt log enter the existing producer artifact. The five-minute
timer is VSTest's test-progress/inactivity timer, not a separate wall-clock timer
for each concurrent test; progress resets it and termination adds time. Decision
193 accepts this distinction. The **first real Windows CI hang** remains a closure
gate: retain the sequence file, stalled test identity, attempt log with observed
elapsed time, timer/termination behavior, and proof that no dump was collected or
uploaded. Fake-runner tests certify command and allowlist behavior only. Sequence
identities and log timing are evidence, not an invented per-test duration field.

The sequence file names the test that did not finish, not where it is stopped. For
that, the CI `dotnet-test` job samples the core test shard: once a minute
`scripts/ci_hang_stacks.py` asks `dotnet-stack` (pinned version, installed at run
time) for the managed stacks of the test processes and keeps the latest snapshot.
The log always gets one `HANG-STACKS samples=...` line. Only when the run ends with
hang or crash evidence does it also get the snapshot: thread ids and method names,
no arguments, values or paths. No memory dump is taken and nothing is added to the
uploaded evidence. A failure of the sampler never changes the result of the run.

Two further closure gates need the first real CI runs. First, the release
zero-flaky gate reads flaky annotations and has no positive count signal yet, so
a missing annotation cannot be told from zero flaky tests; a count notice on
`dotnet / build-test` is deferred until real annotation behavior is observed.
Second, if real VSTest writes a Sequence file on ordinary failures, the hang rule
refuses every retry (fail-closed); the first real ordinary-failure-plus-retry run
must show which case applies. A flaky test is accepted only when an open bug
record names it: a record whose `Status:` starts with fixed, closed, wontfix or
duplicate must be reopened.

Only nonempty regular filenames matching exactly
`re.fullmatch(r"Sequence_[0-9a-fA-F]{32}\.xml", name)` are admitted, each at most
1 MiB and at most eight per attempt. For example,
`Sequence_af6bc426faab481fa504c42e3d52afd2.xml` is valid; `host_Sequence.xml` is not.
Symlinks, junctions and other non-regular entries reject the diagnostic tree.
Empty, oversized or excessive sequences are omitted with the fixed
`hang attachments not uploaded: attachment validation failed` reason and a detailed
diagnostic in `shard.log`; independently valid TRX/log/discovery/coverage remain.
Attachment rejection never makes a failed project pass. Memory dumps, including
unexpected `.dmp` files, are never staged or uploaded. No sequence is fabricated
when VSTest produces none; available logs/TRX remain failed-run evidence.

Decision 191 implied a CI-only exception to ADR 0027's single-execution rule;
decision 193 defines its bounds and supersedes the interim dump choice. CI evidence
**still never contains firmware payloads**. Only sequence diagnostics extend the
logs/TRX/coverage allowlist. Any necessary memory dump must be reproduced locally;
there is no private-Golden or release-artifact upload exception.

### Flaky bug records and merge gate

Both shard and aggregate emit every recovered identity in the log/summary and as
`::warning title=Flaky test::<project> <FQN>` (workflow-command data is escaped).
GitHub's runner retains at most ten warnings per step, so emitting all commands
is not proof that all twenty possible FQNs receive separate PR annotations.
The complete list remains in the log and job summary. The successful aggregate
has no preceding warning producer; its first `Flaky test` annotation is sufficient
to block release. This platform display limit and the pinned runner evidence are
tracked in [the annotation-limit bug](../handoff/bugs/BUG-20260929-ci-rerun-annotation-render-limit.md).
On producer failure, the finalizer chooses the producer-failed error first, attempts
flaky diagnostics best-effort as **unverified**, then always raises that original
producer failure. Missing artifacts, invalid JSON or a failed download cannot mask it.

Before coverage acceptance, the finalizer requires each recomputed flaky FQN to
appear in at least one checkout file matching `docs/handoff/bugs/BUG-*.md`.
The rule is **case-sensitive full FQN only**, bounded on both sides by the absence
of `[A-Za-z0-9_.+]`; Markdown backticks and punctuation other than a dot delimit
it. Thus `Probe.Tests.Case1` does not match `Probe.Tests.Case10` or
`OtherProbe.Tests.Case1`. Separate class/method mentions do not qualify. Missing
records fail with `flaky test has no bug record` naming the project and FQN.
A bug added only in a remote issue, another branch or after checkout cannot pass
this gate. The verifier never writes bug records or calls GitHub.

The commander still links each identity, workflow run and job-local attempts to
its bug record in the review evidence. A passing retry does not fix or close the
bug. Independent exact-head review and applicable owner approval remain required.
Release source CI rejects any flaky observation even if its bug file exists.
