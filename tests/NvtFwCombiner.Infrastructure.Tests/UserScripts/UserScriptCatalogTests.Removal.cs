// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Removal preserves declared use and revokes content approval before exact-version deletion.</summary>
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

    /// <summary>Removing an unused version preserves a used version with the same name and clears orphan consent.</summary>
    [Fact]
    public async Task RemoveDeletesOnlyExactUnusedVersionAndRevokesHash()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity first = await fixture.ImportAsync();
        UserScriptIdentity second = await fixture.ImportAsync(marker: 2);
        fixture.Rules = fixture.Rules.Add(first, [new UserScriptRule("used", "used.yaml")]);
        _ = await fixture.Catalog.SetApprovalAsync(second.Sha256, true, TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();

        UserScriptCatalogSnapshot removed = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.RemoveAsync(second, TestContext.Current.CancellationToken)).Snapshot;
        UserScriptLibraryResult absent = await fixture.Catalog.ReadAsync(second, TestContext.Current.CancellationToken);
        UserScriptApprovalResult consent = await fixture.Catalog.ReadApprovalAsync(second.Sha256, TestContext.Current.CancellationToken);
        UserScriptIdentity reimported = await fixture.ImportAsync(marker: 2);

        Assert.Equal(first, Assert.Single(removed.Entries).Script);
        Assert.True(removed.Revision > before.Revision);
        _ = Assert.NotNull(absent.Failure);
        Assert.Empty(absent.Bytes.ToArray());
        Assert.Equal(new UserScriptApprovalResult(false), consent);
        Assert.Equal(second, reimported);
        Assert.False((await fixture.Catalog.ReadApprovalAsync(reimported.Sha256, TestContext.Current.CancellationToken)).Approved);
        Assert.Null((await fixture.Catalog.ReadAsync(first, TestContext.Current.CancellationToken)).Failure);
    }

    /// <summary>Even a surviving same-hash alias loses consent under the conservative removal rule.</summary>
    [Fact]
    public async Task RemovingAliasRevokesSharedHashApproval()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity first = await fixture.ImportAsync("first.py");
        UserScriptIdentity second = await fixture.ImportAsync("second.py");
        _ = await fixture.Catalog.SetApprovalAsync(first.Sha256, true, TestContext.Current.CancellationToken);

        UserScriptCatalogSnapshot removed = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.RemoveAsync(first, TestContext.Current.CancellationToken)).Snapshot;

        Assert.Equal(second, Assert.Single(removed.Entries).Script);
        Assert.False(Assert.Single(removed.Entries).Approved);
        Assert.False((await fixture.Catalog.ReadApprovalAsync(second.Sha256, TestContext.Current.CancellationToken)).Approved);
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
