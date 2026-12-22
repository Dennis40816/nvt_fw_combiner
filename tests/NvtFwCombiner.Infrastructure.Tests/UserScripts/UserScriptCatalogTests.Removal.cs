// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Removal preserves declared use and preserves exact-version deletion.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>A globally used version cannot be deleted or produce invented rule references.</summary>
    [Fact]
    public async Task GlobalUseRefusesRemovalWithoutWrites()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);

        UserScriptCatalogResult.Refused result = Assert.IsType<UserScriptCatalogResult.Refused>(
            await fixture.Catalog.RemoveAsync(before.Globals[0].Script, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.InUse, result.Failure);
        Assert.Empty(result.UsedByRules);
        AssertUnchanged(before, await fixture.ReadAsync());
    }

    /// <summary>All injected exact rule references are returned without scanning any rule files.</summary>
    [Fact]
    public async Task RuleUseReturnsAllPreventingRules()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptRule first = new("first-rule", "first.yaml");
        UserScriptRule second = new("second-rule", "second.yaml");
        fixture.Rules = fixture.Rules.Add(script, [first, second]);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();

        UserScriptCatalogResult.Refused result = Assert.IsType<UserScriptCatalogResult.Refused>(
            await fixture.Catalog.RemoveAsync(script, TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.InUse, result.Failure);
        Assert.Equal<UserScriptRule>([first, second], result.UsedByRules);
        AssertUnchanged(before, await fixture.ReadAsync());
    }

    /// <summary>Removing an unused version preserves a used version with the same name without creating consent.</summary>
    [Fact]
    public async Task RemoveDeletesOnlyExactUnusedVersion()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity first = await fixture.ImportAsync();
        UserScriptIdentity second = await fixture.ImportAsync(marker: 2);
        fixture.Rules = fixture.Rules.Add(first, [new UserScriptRule("used", "used.yaml")]);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();

        UserScriptCatalogSnapshot removed = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.RemoveAsync(second, TestContext.Current.CancellationToken)).Snapshot;
        UserScriptLibraryResult absent = await fixture.Catalog.ReadAsync(second, TestContext.Current.CancellationToken);
        UserScriptIdentity reimported = await fixture.ImportAsync(marker: 2);

        Assert.Equal(first, Assert.Single(removed.Entries).Script);
        Assert.True(removed.Revision > before.Revision);
        _ = Assert.NotNull(absent.Failure);
        Assert.Empty(absent.Bytes.ToArray());
        Assert.Equal(second, reimported);
        Assert.All((await fixture.ReadAsync()).Entries, static entry => Assert.False(entry.Approved));
        Assert.Null((await fixture.Catalog.ReadAsync(first, TestContext.Current.CancellationToken)).Failure);
    }

    /// <summary>A surviving same-hash alias still requires run-local consent.</summary>
    [Fact]
    public async Task RemovingAliasPreservesOtherVersionWithoutConsent()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity first = await fixture.ImportAsync("first.py");
        UserScriptIdentity second = await fixture.ImportAsync("second.py");

        UserScriptCatalogSnapshot removed = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.RemoveAsync(first, TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal(second, Assert.Single(removed.Entries).Script);
        Assert.False(Assert.Single(removed.Entries).Approved);
        Assert.All((await fixture.ReadAsync()).Entries, static entry => Assert.False(entry.Approved));
    }

    /// <summary>An absent exact version refuses removal without changing persisted revision or content.</summary>
    [Fact]
    public async Task MissingRemovalPreservesCatalog()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);

        UserScriptCatalogResult.Refused result = Assert.IsType<UserScriptCatalogResult.Refused>(await fixture.Catalog.RemoveAsync(
            new("missing.py", new string('a', 64)), TestContext.Current.CancellationToken));

        Assert.Equal(UserScriptStoreFailure.NotFound, result.Failure);
        Assert.Empty(result.UsedByRules);
        AssertUnchanged(before, await fixture.ReadAsync());
    }
}
