// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Reusable settings-write and exact-version removal contract over adapter-specific fixtures.</summary>
public abstract partial class UserScriptCatalogContractTests
{
    /// <summary>Boundary violations use values, without measuring elapsed time.</summary>
    public static TheoryData<TimeSpan> RejectedTimeouts =>
    [
        TimeSpan.MinValue,
        TimeSpan.FromSeconds(-1),
        TimeSpan.Zero,
        TimeSpan.FromTicks(TimeSpan.TicksPerSecond - 1),
        TimeSpan.FromSeconds(1.5),
        TimeSpan.FromSeconds(UserScriptLimits.MaximumTimeoutSeconds) + TimeSpan.FromTicks(1),
        TimeSpan.MaxValue,
    ];

    /// <summary>The application supplies path-free, uniquely identified interpreters for both languages.</summary>
    [Fact]
    public async Task CatalogDeclaresKnownInterpretersWithoutChangingRevisionOnRead()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        UserScriptCatalogSnapshot after = await ReadAsync(catalog);

        Assert.NotEmpty(before.Interpreters);
        Assert.Equal(before.Interpreters.Length, before.Interpreters.Select(item => item.Id).Distinct().Count());
        Assert.Contains(before.Interpreters, item => item.Language == UserScriptLanguage.Python);
        Assert.Contains(before.Interpreters, item => item.Language == UserScriptLanguage.PowerShell);
        Assert.All(before.Interpreters, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.False(string.IsNullOrWhiteSpace(item.Version));
            Assert.True(Enum.IsDefined(item.Language));
        });
        AssertCatalogUnchanged(before, after);
    }

    /// <summary>One save replaces execution order and retains explicit and automatic settings without consent.</summary>
    [Fact]
    public async Task SaveReplacesOrderAndPreservesSettingsWithoutApprovingOrRunning()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptInterpreterId python = before.Interpreters.First(item => item.Language == UserScriptLanguage.Python).Id;
        ImmutableArray<UserScriptGlobalEntry> replacement =
        [
            new(before.Globals[1].Script, TimeSpan.FromSeconds(12), python),
            new(before.Globals[0].Script),
        ];

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new(replacement, before.Revision), CancellationToken.None)).Snapshot;
        UserScriptCatalogSnapshot read = await ReadAsync(catalog);

        Assert.Equal<UserScriptGlobalEntry>(replacement, saved.Globals);
        Assert.Equal<UserScriptGlobalEntry>(replacement, read.Globals);
        Assert.NotEqual(before.Revision, saved.Revision);
        Assert.Equal(saved.Revision, read.Revision);
        Assert.Equal(before.Entries.Select(item => item.Approved), read.Entries.Select(item => item.Approved));
        Assert.Equal(before.LastRun, read.LastRun);
        Assert.Equal<UserScriptInterpreter>(before.Interpreters, read.Interpreters);
        Assert.Empty(saved.SkippedGlobals);
    }

    /// <summary>Both inclusive host bounds and a whole-second setting between them round-trip.</summary>
    [Theory]
    [InlineData(1.0)]
    [InlineData(600.0)]
    [InlineData(45.0)]
    public async Task TimeoutWithinHostBoundsRoundTrips(double seconds)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptGlobalEntry entry = new(before.Globals[0].Script, TimeSpan.FromSeconds(seconds));

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new([entry], before.Revision), CancellationToken.None)).Snapshot;

        Assert.Equal(entry, Assert.Single(saved.Globals));
        Assert.Equal(entry, Assert.Single((await ReadAsync(catalog)).Globals));
    }

    /// <summary>PowerShell settings accept only a declared interpreter of the same language.</summary>
    [Fact]
    public async Task ImportedPowerShellCanBeSavedWithKnownInterpreter()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Empty);
        UserScriptIdentity script = Assert.IsType<UserScriptIdentity>(
            (await catalog.ImportAsync("imported.ps1", ImportSource("imported.ps1"), CancellationToken.None)).Identity);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptInterpreterId interpreter = before.Interpreters.First(item => item.Language == UserScriptLanguage.PowerShell).Id;
        UserScriptGlobalEntry entry = new(script, null, interpreter);

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new([entry], before.Revision), CancellationToken.None)).Snapshot;

        Assert.Equal(entry, Assert.Single(saved.Globals));
        Assert.False(Assert.Single(saved.Entries).Approved);
    }

    /// <summary>Removing a global is a shorter whole-list save; clearing never deletes imported bytes.</summary>
    [Fact]
    public async Task ShorterAndEmptySavesRemoveOnlyGlobalReferences()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        UserScriptCatalogSnapshot shorter = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new([before.Globals[0]], before.Revision), CancellationToken.None)).Snapshot;
        UserScriptCatalogSnapshot empty = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new([], shorter.Revision), CancellationToken.None)).Snapshot;

        Assert.Equal(before.Globals[0], Assert.Single(shorter.Globals));
        Assert.Empty(empty.Globals);
        Assert.Equal(before.Entries.Length, empty.Entries.Length);
        Assert.NotEqual(shorter.Revision, empty.Revision);
        Assert.Null((await catalog.ReadAsync(before.Globals[1].Script, CancellationToken.None)).Failure);
    }

    /// <summary>An edit cannot overwrite a successful intervening global save.</summary>
    [Fact]
    public async Task StaleRevisionRefusesWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptCatalogSnapshot current = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new([before.Globals[0]], before.Revision), CancellationToken.None)).Snapshot;

        await AssertRejectedAsync(catalog, current, new([], before.Revision), UserScriptStoreFailure.StaleRevision);
    }

    /// <summary>Library mutations invalidate edits even when the global list has not changed.</summary>
    [Fact]
    public async Task ImportInvalidatesEarlierRevision()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        _ = await catalog.ImportAsync("imported.py", ImportSource("imported.py"), CancellationToken.None);
        UserScriptCatalogSnapshot current = await ReadAsync(catalog);

        await AssertRejectedAsync(catalog, current, new([], before.Revision), UserScriptStoreFailure.StaleRevision);
    }

    /// <summary>Duplicates are exact imported identities and cannot partially replace the list.</summary>
    [Fact]
    public async Task DuplicateScriptRefusesWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        await AssertRejectedAsync(catalog, before, new([before.Globals[0], before.Globals[0]], before.Revision),
            UserScriptStoreFailure.DuplicateScript);
    }

    /// <summary>A missing hash is not admitted merely because its filename exists.</summary>
    [Fact]
    public async Task MissingLibraryVersionRefusesWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptGlobalEntry missing = new(new UserScriptIdentity(before.Globals[0].Script.Name, UiPortSamples.OtherHash));

        await AssertRejectedAsync(catalog, before, new([before.Globals[1], missing], before.Revision), UserScriptStoreFailure.NotFound);
    }

    /// <summary>Every out-of-bounds or fractional timeout refuses the complete edit, including a valid prefix.</summary>
    [Theory]
    [MemberData(nameof(RejectedTimeouts))]
    public async Task InvalidTimeoutRefusesWithoutWriting(TimeSpan timeout)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        await AssertRejectedAsync(catalog, before,
            new([before.Globals[1], new(before.Globals[0].Script, timeout)], before.Revision), UserScriptStoreFailure.InvalidTimeout);
    }

    /// <summary>An unknown interpreter ID, including path-shaped input, is never an executable selection.</summary>
    [Theory]
    [InlineData("unknown-interpreter")]
    [InlineData("/untrusted/python.exe")]
    public async Task UnknownInterpreterRefusesWithoutWriting(string identity)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        await AssertRejectedAsync(catalog, before,
            new([new(before.Globals[0].Script, null, new(identity))], before.Revision), UserScriptStoreFailure.InterpreterNotFound);
    }

    /// <summary>Known interpreters cannot cross the script's declared language.</summary>
    [Fact]
    public async Task WrongLanguageInterpreterRefusesWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptInterpreterId interpreter = before.Interpreters.First(item => item.Language == UserScriptLanguage.PowerShell).Id;

        await AssertRejectedAsync(catalog, before,
            new([new(before.Globals[0].Script, null, interpreter)], before.Revision), UserScriptStoreFailure.InterpreterLanguageMismatch);
    }

    /// <summary>An uninitialized list is distinct from an intentional empty replacement.</summary>
    [Fact]
    public async Task UninitializedListRefusesWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        await AssertRejectedAsync(catalog, before, new(default, before.Revision), UserScriptStoreFailure.InvalidGlobals);
    }

    /// <summary>Global-only use prevents deletion without inventing a rule reference.</summary>
    [Fact]
    public async Task GlobalUsePreventsRemovalWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        UserScriptCatalogResult.Refused refusal = Assert.IsType<UserScriptCatalogResult.Refused>(
            await catalog.RemoveAsync(before.Globals[1].Script, CancellationToken.None));

        Assert.Equal(UserScriptStoreFailure.InUse, refusal.Failure);
        Assert.Empty(refusal.UsedByRules);
        AssertCatalogUnchanged(before, await ReadAsync(catalog));
    }

    /// <summary>Clearing globals cannot erase the rules preventing deletion.</summary>
    [Fact]
    public async Task RuleUsePreventsRemovalAndReturnsExactRules()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptCatalogSnapshot cleared = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new([], before.Revision), CancellationToken.None)).Snapshot;

        UserScriptCatalogResult.Refused refusal = Assert.IsType<UserScriptCatalogResult.Refused>(
            await catalog.RemoveAsync(before.Entries[0].Script, CancellationToken.None));

        Assert.Equal(UserScriptStoreFailure.InUse, refusal.Failure);
        Assert.Equal<UserScriptRule>(before.Entries[0].UsedByRules, refusal.UsedByRules);
        AssertCatalogUnchanged(cleared, await ReadAsync(catalog));
    }

    /// <summary>Removal targets a version, even when another version with the same name remains in use.</summary>
    [Fact]
    public async Task RemoveDeletesOnlyUnusedImportedVersion()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot original = await ReadAsync(catalog);
        UserScriptIdentity imported = Assert.IsType<UserScriptIdentity>(
            (await catalog.ImportAsync(original.Entries[0].Script.Name, ImportSource("import.py"), CancellationToken.None)).Identity);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        UserScriptCatalogSnapshot removed = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.RemoveAsync(imported, CancellationToken.None)).Snapshot;
        UserScriptLibraryResult missing = await catalog.ReadAsync(imported, CancellationToken.None);

        Assert.NotEqual(before.Revision, removed.Revision);
        Assert.Equal(original.Entries.Length, removed.Entries.Length);
        Assert.DoesNotContain(removed.Entries, item => item.Script == imported);
        Assert.Equal<UserScriptGlobalEntry>(original.Globals, removed.Globals);
        _ = Assert.NotNull(missing.Failure);
        Assert.Empty(missing.Bytes.ToArray());
        Assert.Null((await catalog.ReadAsync(original.Entries[0].Script, CancellationToken.None)).Failure);
        await AssertRejectedAsync(catalog, removed, new([], before.Revision), UserScriptStoreFailure.StaleRevision);
    }

    /// <summary>A missing imported identity returns a typed refusal without changing the library.</summary>
    [Fact]
    public async Task MissingVersionRemovalRefusesWithoutWriting()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);

        UserScriptCatalogResult.Refused refusal = Assert.IsType<UserScriptCatalogResult.Refused>(
            await catalog.RemoveAsync(new("missing.py", UiPortSamples.OtherHash), CancellationToken.None));

        Assert.Equal(UserScriptStoreFailure.NotFound, refusal.Failure);
        Assert.Empty(refusal.UsedByRules);
        AssertCatalogUnchanged(before, await ReadAsync(catalog));
    }

    /// <summary>Pre-cancelled writes return a typed refusal and preserve the catalog.</summary>
    [Fact]
    public async Task CancellationRefusesBothWritesWithoutMutation()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        UserScriptCatalogResult saved = await catalog.SaveGlobalsAsync(new([], before.Revision), cancellation.Token);
        UserScriptCatalogResult removed = await catalog.RemoveAsync(before.Entries[0].Script, cancellation.Token);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(saved).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(removed).Failure);
        AssertCatalogUnchanged(before, await ReadAsync(catalog));
    }

    /// <summary>Malformed elements cannot publish a partially valid global list.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NullEntryOrIdentityRefusesWithoutWriting(bool nullIdentity)
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        UserScriptGlobalEntry invalid = nullIdentity ? new(null!) : null!;

        await AssertRejectedAsync(catalog, before, new([before.Globals[0], invalid], before.Revision),
            UserScriptStoreFailure.InvalidGlobals);
    }

    /// <summary>Distinct imported hashes sharing a filename are valid separate global steps.</summary>
    [Fact]
    public async Task DifferentVersionsOfSameNameAreNotDuplicates()
    {
        IUserScriptCatalog catalog = Create(UiPortSample.Normal);
        UserScriptCatalogSnapshot original = await ReadAsync(catalog);
        UserScriptIdentity imported = Assert.IsType<UserScriptIdentity>(
            (await catalog.ImportAsync(original.Globals[0].Script.Name, ImportSource("import.py"), CancellationToken.None)).Identity);
        UserScriptCatalogSnapshot before = await ReadAsync(catalog);
        ImmutableArray<UserScriptGlobalEntry> entries = [before.Globals[0], new(imported)];

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(
            await catalog.SaveGlobalsAsync(new(entries, before.Revision), CancellationToken.None)).Snapshot;

        Assert.Equal<UserScriptGlobalEntry>(entries, saved.Globals);
        Assert.NotEqual(entries[0].Script.Sha256, entries[1].Script.Sha256);
    }

    /// <summary>Existing construction and one-value deconstruction remain source compatible.</summary>
    [Fact]
    public void LegacyRefusalHasEmptyUsageAndSingleValueDeconstruction()
    {
        UserScriptCatalogResult.Refused refusal = new(UserScriptStoreFailure.Unavailable);

        refusal.Deconstruct(out UserScriptStoreFailure failure);

        Assert.Equal(UserScriptStoreFailure.Unavailable, failure);
        Assert.Empty(refusal.UsedByRules);
    }

    private static async Task AssertRejectedAsync(IUserScriptCatalog catalog, UserScriptCatalogSnapshot before,
        UserScriptGlobalsEdit edit, UserScriptStoreFailure expected)
    {
        UserScriptCatalogResult.Refused refusal = Assert.IsType<UserScriptCatalogResult.Refused>(
            await catalog.SaveGlobalsAsync(edit, CancellationToken.None));

        Assert.Equal(expected, refusal.Failure);
        Assert.Empty(refusal.UsedByRules);
        AssertCatalogUnchanged(before, await ReadAsync(catalog));
    }

    /// <summary>Compares every catalog fact after an operation that must leave its state unchanged.</summary>
    protected static void AssertCatalogUnchanged(UserScriptCatalogSnapshot before, UserScriptCatalogSnapshot after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, after.Globals);
        Assert.Equal(before.Entries.Select(item => (item.Script, item.Language, item.Approved)),
            after.Entries.Select(item => (item.Script, item.Language, item.Approved)));
        Assert.Equal(before.Entries.SelectMany(item => item.UsedByRules.Select(rule => (item.Script, rule))),
            after.Entries.SelectMany(item => item.UsedByRules.Select(rule => (item.Script, rule))));
        Assert.Equal<UserScriptInterpreter>(before.Interpreters, after.Interpreters);
        Assert.True(before.SkippedGlobals.SetEquals(after.SkippedGlobals));
        Assert.Equal(before.LastRun, after.LastRun);
    }
}
