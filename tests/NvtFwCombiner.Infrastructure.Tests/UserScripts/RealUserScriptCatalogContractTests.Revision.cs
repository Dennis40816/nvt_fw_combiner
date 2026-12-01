// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Missing revision evidence refuses real store mutations without resetting persisted state.</summary>
public sealed partial class RealUserScriptCatalogContractTests
{
    /// <summary>An approval document alone proves that a missing revision cannot mean a new store.</summary>
    [Fact]
    public async Task MissingRevisionAfterApprovalRefusesReadAndWrites()
    {
        using ScriptCatalogFixture fixture = new();
        string hash = new('a', 64);
        Assert.Equal(new UserScriptApprovalResult(true),
            await fixture.Catalog.SetApprovalAsync(hash, true, TestContext.Current.CancellationToken));

        await AssertMissingRevisionRefusesAsync(fixture, new UserScriptIdentity("missing.py", hash));
    }

    /// <summary>An empty saved settings document still proves that a revision was reserved.</summary>
    [Fact]
    public async Task MissingRevisionAfterGlobalsRefusesReadAndWrites()
    {
        using ScriptCatalogFixture fixture = new();
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([], 0), TestContext.Current.CancellationToken));

        await AssertMissingRevisionRefusesAsync(fixture, new UserScriptIdentity("missing.py", new string('a', 64)));
    }

    /// <summary>An imported source alone prevents all writers from recreating a lost revision.</summary>
    [Fact]
    public async Task MissingRevisionAfterImportRefusesReadAndWrites()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();

        await AssertMissingRevisionRefusesAsync(fixture, script);
    }

    /// <summary>A revision-one edit cannot replay after a revision-two save and subsequent ledger loss.</summary>
    [Fact]
    public async Task StaleEditCannotReplayAfterRevisionLoss()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        UserScriptGlobalsEdit stale = new([new(script)], before.Revision);
        UserScriptCatalogSnapshot current = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.SaveGlobalsAsync(new([new(script, TimeSpan.FromSeconds(7))], before.Revision),
                TestContext.Current.CancellationToken)).Snapshot;
        Assert.Equal(1, before.Revision);
        Assert.Equal(2, current.Revision);
        File.Delete(fixture.Workspace.PathFor("user/script-revision.json"));
        Dictionary<string, byte[]> bytes = await ReadStoreBytesAsync(fixture);
        UserScriptCatalog restarted = fixture.CreateCatalog();

        UserScriptCatalogResult read = await restarted.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult reset = await restarted.SaveGlobalsAsync(new([], 0), TestContext.Current.CancellationToken);
        UserScriptCatalogResult replay = await restarted.SaveGlobalsAsync(stale, TestContext.Current.CancellationToken);

        AssertRevisionUnavailable(read);
        AssertRevisionUnavailable(reset);
        AssertRevisionUnavailable(replay);
        await AssertStoreBytesAsync(fixture, bytes);
    }

    /// <summary>A genuinely empty store reads as zero and creates revision one on its first settings save.</summary>
    [Fact]
    public async Task NewStoreInitializesAfterRevisionZeroRead()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        Assert.Equal(0, before.Revision);
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-revision.json")));

        UserScriptCatalogSnapshot saved = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken)).Snapshot;
        UserScriptCatalogSnapshot restarted = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());

        Assert.Equal(1, saved.Revision);
        Assert.Equal(saved.Revision, restarted.Revision);
        Assert.Empty(restarted.Globals);
        Assert.True(File.Exists(fixture.Workspace.PathFor("user/script-revision.json")));
    }

    /// <summary>Unrelated files and empty import directories do not manufacture initialization evidence.</summary>
    [Fact]
    public async Task EmptyImportDirectoriesStillAllowFirstImport()
    {
        using ScriptCatalogFixture fixture = new();
        _ = Directory.CreateDirectory(fixture.Workspace.PathFor("user/scripts/script.py"));
        string unrelated = fixture.Workspace.Write("user/notes.txt", [9]);
        UserScriptCatalogSnapshot before = await fixture.ReadAsync();
        Assert.Equal(0, before.Revision);

        UserScriptIdentity script = await fixture.ImportAsync();
        UserScriptCatalogSnapshot after = await fixture.ReadAsync();

        Assert.Equal(1, after.Revision);
        Assert.Equal(script, Assert.Single(after.Entries).Script);
        byte[] kept = await ScriptCatalogFixture.ReadBytesAsync(unrelated);
        Assert.Equal<byte>([9], kept);
    }

    private static async Task AssertMissingRevisionRefusesAsync(ScriptCatalogFixture fixture, UserScriptIdentity script)
    {
        File.Delete(fixture.Workspace.PathFor("user/script-revision.json"));
        Dictionary<string, byte[]> before = await ReadStoreBytesAsync(fixture);
        UserScriptCatalog restarted = fixture.CreateCatalog();
        string source = fixture.Workspace.Write("candidate.py", [3]);

        await AssertCatalogStorageRefusedAsync(restarted, script, UserScriptStoreFailure.Unavailable);
        UserScriptApprovalResult approval = await restarted.SetApprovalAsync(new string('b', 64), true,
            TestContext.Current.CancellationToken);
        UserScriptLibraryResult import = await restarted.ImportAsync("candidate.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptApprovalResult(false, UserScriptStoreFailure.Unavailable), approval);
        AssertLibraryRefused(UserScriptStoreFailure.Unavailable, import);
        await AssertStoreBytesAsync(fixture, before);
    }

    private static void AssertRevisionUnavailable(UserScriptCatalogResult result)
    {
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
    }

    private static async Task<Dictionary<string, byte[]>> ReadStoreBytesAsync(ScriptCatalogFixture fixture)
    {
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), "*", SearchOption.AllDirectories))
        {
            bytes.Add(path, await ScriptCatalogFixture.ReadBytesAsync(path));
        }

        return bytes;
    }

    private static async Task AssertStoreBytesAsync(ScriptCatalogFixture fixture, Dictionary<string, byte[]> expected)
    {
        Dictionary<string, byte[]> actual = await ReadStoreBytesAsync(fixture);
        Assert.Equal<string>(expected.Keys.Order(StringComparer.Ordinal), actual.Keys.Order(StringComparer.Ordinal));
        foreach ((string path, byte[] bytes) in expected)
        {
            Assert.Equal(bytes, actual[path]);
        }

        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-revision.json")));
    }
}
