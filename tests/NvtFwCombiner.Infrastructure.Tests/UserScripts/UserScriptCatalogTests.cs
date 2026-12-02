// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Catalog contract exercised through real version, approval and settings storage.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>Empty, normal and long catalogs retain every verified identity and ordered global.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(500)]
    public async Task CatalogReturnsEveryVerifiedVersionAndGlobal(int count)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot seeded = await fixture.SeedAsync(count);

        UserScriptCatalogSnapshot read = await fixture.ReadAsync();

        Assert.Equal(count, read.Entries.Length);
        Assert.Equal(count, read.Globals.Length);
        Assert.Equal<UserScriptGlobalEntry>(seeded.Globals, read.Globals);
        Assert.All(read.Entries, static entry => Assert.False(entry.Approved));
        Assert.All(read.Entries, static entry => Assert.True(UserScriptIdentity.IsValidSha256(entry.Script.Sha256)));
        Assert.Empty(read.SkippedGlobals);
        Assert.Null(read.LastRun);
    }

    /// <summary>Sources retain exact bytes and language without automatic consent or global selection.</summary>
    [Theory]
    [InlineData("imported.py", UserScriptLanguage.Python)]
    [InlineData("imported.ps1", UserScriptLanguage.PowerShell)]
    public async Task ImportListsVerifiedUnapprovedBytes(string name, UserScriptLanguage language)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync(name);

        UserScriptLibraryResult source = await fixture.Catalog.ReadAsync(script, TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot read = await fixture.ReadAsync();

        Assert.Equal<byte>([1], source.Bytes.ToArray());
        Assert.Equal(new UserScriptCatalogEntry(script, language, false, []), Assert.Single(read.Entries));
        Assert.Empty(read.Globals);
    }

    /// <summary>Only declared interpreters expose opaque identities, language, names and parsed versions.</summary>
    [Fact]
    public async Task InterpretersArePathFreeAndReadsKeepRevision()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace,
            new(fixture.Workspace.PathFor("python3"), fixture.Workspace.PathFor("pwsh")));
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();

        UserScriptCatalogSnapshot after = await fixture.ReadAsync();

        Assert.Equal<UserScriptInterpreter>(
        [
            new(new UserScriptInterpreterId("python-main"), UserScriptLanguage.Python, "Python", "3.13"),
            new(new UserScriptInterpreterId("powershell-main"), UserScriptLanguage.PowerShell, "PowerShell", "7.5"),
        ], after.Interpreters);
        Assert.Equal(before.Revision, after.Revision);
    }

    /// <summary>Run-local exact skips retain stale identities without changing storage or matching a new hash.</summary>
    [Fact]
    public async Task SkipsAreExactAndNeverPersisted()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        UserScriptIdentity current = before.Globals[0].Script;
        UserScriptIdentity stale = new(current.Name, new string('a', 64));
        UserScriptRule rule = new("user-rule", "rule.yaml");
        fixture.Rules = fixture.Rules.Add(current, [rule]);

        UserScriptCatalogSnapshot selected = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.ReadCatalogAsync([stale], TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot after = await fixture.ReadAsync();

        Assert.Equal(stale, Assert.Single(selected.SkippedGlobals));
        Assert.DoesNotContain(current, selected.SkippedGlobals);
        Assert.Equal(rule, Assert.Single(selected.Entries[0].UsedByRules));
        Assert.Empty(after.SkippedGlobals);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, after.Globals);
    }

    /// <summary>Consent addresses exact hashes and revocation persists through an independent adapter.</summary>
    [Fact]
    public async Task ApprovalDoesNotCarryToChangedContentAndCanBeRevoked()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptIdentity changed = await fixture.ImportAsync(marker: 2);

        UserScriptApprovalResult approved = await fixture.Catalog.SetApprovalAsync(script.Sha256, true, TestContext.Current.CancellationToken);
        UserScriptApprovalResult other = await fixture.Catalog.ReadApprovalAsync(changed.Sha256, TestContext.Current.CancellationToken);
        UserScriptApprovalResult revoked = await fixture.Catalog.SetApprovalAsync(script.Sha256, false, TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot after = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());

        Assert.Equal(new UserScriptApprovalResult(true), approved);
        Assert.Equal(new UserScriptApprovalResult(false), other);
        Assert.Equal(new UserScriptApprovalResult(false), revoked);
        Assert.All(after.Entries, static entry => Assert.False(entry.Approved));
    }

    /// <summary>One complete save replaces order and preserves settings without changing consent.</summary>
    [Fact]
    public async Task SaveReplacesOrderAndSettingsWithoutApproving()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        ImmutableArray<UserScriptGlobalEntry> replacement =
        [new(before.Globals[1].Script, TimeSpan.FromSeconds(12), before.Interpreters[0].Id), before.Globals[0]];

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new(replacement, before.Revision), TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot read = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());

        Assert.Equal<UserScriptGlobalEntry>(replacement, read.Globals);
        Assert.Equal<UserScriptGlobalEntry>(replacement, saved.Globals);
        Assert.True(saved.Revision > before.Revision);
        Assert.Equal(saved.Revision, read.Revision);
        Assert.All(read.Entries, static entry => Assert.False(entry.Approved));
        Assert.Empty(saved.SkippedGlobals);
    }

    /// <summary>The inclusive whole-second host timeout bounds round-trip exactly.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(UserScriptLimits.MaximumTimeoutSeconds)]
    public async Task WholeSecondTimeoutBoundsRoundTrip(int seconds)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        UserScriptGlobalEntry entry = new(before.Globals[0].Script, TimeSpan.FromSeconds(seconds));

        _ = await fixture.Catalog.SaveGlobalsAsync(new([entry], before.Revision), TestContext.Current.CancellationToken);

        Assert.Equal(entry, Assert.Single((await fixture.ReadAsync()).Globals));
    }

    /// <summary>PowerShell settings accept a declared PowerShell identity, never an executable path.</summary>
    [Fact]
    public async Task PowerShellAcceptsItsKnownInterpreter()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync("script.ps1");
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        UserScriptGlobalEntry entry = new(script, null, before.Interpreters[1].Id);

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([entry], before.Revision), TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal(entry, Assert.Single(saved.Globals));
        Assert.False(Assert.Single(saved.Entries).Approved);
    }

    /// <summary>Shorter and empty saves remove references only, retaining imported bytes.</summary>
    [Fact]
    public async Task ShorterAndEmptyGlobalsKeepLibrary()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);

        UserScriptCatalogSnapshot shorter = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([before.Globals[0]], before.Revision), TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot cleared = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([], shorter.Revision), TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal(before.Globals[0], Assert.Single(shorter.Globals));
        Assert.Empty(cleared.Globals);
        Assert.Equal<UserScriptCatalogEntry>(before.Entries, cleared.Entries);
        Assert.Null((await fixture.Catalog.ReadAsync(before.Entries[1].Script, TestContext.Current.CancellationToken)).Failure);
    }
}
