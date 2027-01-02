# Concept owners

This index lists the shared concepts that agents copied most often, and where each one lives.
Search it before you add a helper. If a concept is listed, reuse or extend its owner.

Why it exists: the NFC size audit of 2026-12-02 traced eight duplicate cases to their commits.
Three were parallel paths by design with no step that deletes the old one. Four did not reuse code from the same
change or an earlier one. In one, the first copy was private, so new code could not call it.
The rule to search first was written down, but nothing checked it.

## How the check works

`ConceptOwnerRatchetTests` (in `tests/NvtFwCombiner.Architecture.Tests`) reads
[`concept-owner-baselines.json`](concept-owner-baselines.json). For each concept the file holds a pattern and a count of
today's inline uses per source file.

- A file may keep its count or lower it.
- A file that is not listed may not use the pattern at all.
- Lower a count when you remove a use. Never raise one. A higher count needs an owner decision.

The test sees pasted and inline uses. It does not see a second implementation written in another way.

## Concepts

| Concept | Owner today | Inline uses today | What to do |
|---|---|---|---|
| SHA-256 of bytes | `CanonicalSha256.Compute` (Domain) | 5 in 4 files, two of them in the shared owner (exact bytes and stream) | Reuse `Compute` for exact byte spans, or for a stream from its current position. The three other uses return raw digest bytes or hash incrementally with their own checks. Inline counts may only shrink. |
| Lowercase SHA-256 digest predicate | `CanonicalSha256` (Domain); `Nvt.Core.Launcher.Contracts.ContractValidation.IsLowerHex` (VersionManagement) | 2 file allowances: the Domain implementation and the retired catalog codec | Reuse `IsValid` for Domain consumers, including IC-tree receipts, and `ContractValidation.IsLowerHex(value, 64)` for VersionManagement SHA-256. Preserve boundary null handling and failures. |
| Hex text of bytes | none yet | 9 in 9 files | Same owner as SHA-256 when the text is a digest. `Convert.ToHexStringLower` is the platform call. |
| Full path before a guard check | `ProtectedPathGuard` (Infrastructure); `ManagedPathSafety` (version management); `WindowsNoFollowPath` (Platform no-follow custody) | 177 in 86 files | Call a guard. Do not call `Path.GetFullPath` in new code. |
| Region-kind string to `FirmwareRegionKind` | `FirmwareRegion.ParseKind` (Domain) | 12 arms in 1 file | Family and IC readers share the Domain parser and report errors at their own declaration sites. |

"Inline uses" are matches of the pattern in `concept-owner-baselines.json`, measured on `1.3.0` at ca0968807.
The SHA-256 and hex rows were measured again after the digest consolidation (item C13).

The digest predicate row was measured after slice a4a. Its ratchet also recognizes case-insensitive and
length-parameterized hex checks so a composed or inline copy cannot bypass the count. Those input sets
stay distinct. The exact remaining files, including excluded and VersionManagement sites, are named
in the baseline; their allowances may only shrink.
VersionManagement keeps its separate dependency boundary: Core's public `ContractValidation.IsLowerHex`
serves package source commits (40 characters) and all managed-version digests (64 characters).
Registry, Catalog, package and state admission call that owner directly. No firmware Domain reference
is added to the Launcher dependency closure. The nine displaced digest implementations have no
remaining allowance; the retired catalog codec's pre-existing allowance is retained.
`CanonicalSha256.IsValid(ReadOnlySpan<char>)` is public for Application and Infrastructure consumers
through their existing Domain references. Null text converts to an empty span and returns false;
the route boundary reads the original string length first to retain its `NullReferenceException`.
`Require` stays internal and retains its argument validation contract.

Launcher slice 5 (Core 0.9.15): parent process lifetime and inherited Bootstrap identity now use
`Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease` and
`InheritedManagedBootstrapIdentityContext`. Executable custody belongs to
`Nvt.Core.Launcher.Windows.StableManagedExecutableLaunchLease`, reached through the public Core
repository for application launch. Stable handoff, its receipt and parent START authority belong to
Core Transport. NFC retains product values and the existing `CoreExperienceTranslation` /
`CoreExperienceDependencies` adapters. The adoption only lowers affected SHA-256, hex and full-path
allowances; it adds no baseline entry.

N-71 step 8 (Core 0.9.17): registry and environment self-test contracts, version-management
snapshots and experience, and managed-application startup coordination use Core's public types.
NFC retains the production registry ID and 16-entry ceiling in `VersionManagementCoreLimits`,
strict registry/catalog admission, transport policy, localized replica roles, and composition in
`CoreExperienceDependencies.CreateExperience`. The NFC facade and registry/result translations
are deleted; product adapters forward Core contracts directly.

`FirmwareFingerprintWriter` (Domain) writes the length-prefixed `name=value` fingerprint lines. Reuse its
`AppendField`, `AppendInteger`, `AppendEnum` and `AppendRange`. `CapabilityDefinitionFingerprint` keeps its own
`;`-terminated form, because a change there would change stored fingerprints.

## Search before you add a helper

Run the search for your concept first. Write the query and the result in the `searched:` line of the PR description.

```text
git grep -n -E "SHA256\.(HashData|Create)|HashAlgorithmName\.SHA256" -- src
git grep -n -E "Convert\.ToHexString|ToString\(\"[xX]2\"\)" -- src
git grep -n "Path.GetFullPath(" -- src
git grep -n -E "\"[^\"]+\" *=> *FirmwareRegionKind\." -- src
```

## Add a concept

1. Add the concept to `concept-owner-baselines.json` with a pattern, an owner text and today's per-file counts.
2. Add its name to `ConceptOwnerRatchetTests` (both the name check and the theory data).
3. Add a row to the table above.
