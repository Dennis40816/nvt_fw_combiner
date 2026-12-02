// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Strict document admission and link refusal preserve user data and never manufacture consent.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>A stopped import leaves the atomic writer's sibling files, and the store stays usable.</summary>
    [Theory]
    [InlineData(AtomicFileWriteScope.TemporarySuffix)]
    [InlineData(AtomicFileWriteScope.LeaseSuffix)]
    public async Task InterruptedImportSiblingKeepsTheCatalogUsable(string suffix)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        string sibling = fixture.Workspace.Write(
            Path.Combine("user", "scripts", script.Name, AtomicFileWriteScope.SiblingName(new string('a', 64), suffix)), [9]);

        UserScriptCatalogSnapshot snapshot = await fixture.ReadAsync();
        UserScriptCatalogResult save = await fixture.Catalog.SaveGlobalsAsync(
            new([], snapshot.Revision), TestContext.Current.CancellationToken);

        Assert.Equal(script, Assert.Single(snapshot.Entries).Script);
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(save);
        Assert.True(File.Exists(sibling));
    }

    /// <summary>Only the writer's sibling of a version is ignored. Every other unknown file still refuses.</summary>
    [Theory]
    [InlineData("notes.txt")]
    [InlineData(".DS_Store")]
    [InlineData(".tmp")]
    [InlineData(".lease")]
    [InlineData("..tmp")]
    [InlineData(".other.0123456789abcdef0123456789abcdef.tmp")]
    [InlineData(".aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.not-a-guid.tmp")]
    public async Task UnknownFileBesideAVersionRefusesTheCatalog(string name)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        _ = fixture.Workspace.Write(Path.Combine("user", "scripts", script.Name, name), [9]);

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
    }

    /// <summary>Malformed, unknown, duplicate, missing and mistyped fields cannot become an empty settings list.</summary>
    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"schemaVersion\":2,\"entries\":[]}")]
    [InlineData("{\"schemaVersion\":1,\"entries\":[],\"extra\":true}")]
    [InlineData("{\"schemaVersion\":1,\"entries\":[],\"entries\":[]}")]
    [InlineData("{\"schemaVersion\":1,\"entries\":null}")]
    [InlineData("{\"schemaVersion\":1,\"entries\":[null]}")]
    [InlineData("{\"schemaVersion\":1,\"entries\":[{}]}")]
    [InlineData("{\"schemaVersion\":\"1\",\"entries\":[]}")]
    public async Task InvalidGlobalsDocumentIsPreservedAndRefusesSave(string json)
    {
        using ScriptCatalogFixture fixture = new();
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        string path = fixture.Workspace.Write("user/script-globals.json", bytes);

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult save = await fixture.Catalog.SaveGlobalsAsync(new([], 0), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidGlobals, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
        Assert.Equal(UserScriptStoreFailure.InvalidGlobals, Assert.IsType<UserScriptCatalogResult.Refused>(save).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-revision.json")));
    }

    /// <summary>Entry fields reject absent, duplicate, unknown, noncanonical and fractional persisted values.</summary>
    [Theory]
    [InlineData("\"timeoutSeconds\":null")]
    [InlineData("\"timeoutSeconds\":1.5,\"interpreterId\":null")]
    [InlineData("\"timeoutSeconds\":null,\"interpreterId\":null,\"extra\":0")]
    [InlineData("\"timeoutSeconds\":null,\"interpreterId\":null,\"name\":\"script.py\"")]
    public async Task InvalidGlobalEntryCannotBeAdmitted(string fields)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        string json = "{\"schemaVersion\":1,\"entries\":[{\"name\":\"script.py\",\"sha256\":\"" + script.Sha256 + "\"," + fields + "}]}";
        _ = fixture.Workspace.Write("user/script-globals.json", Encoding.UTF8.GetBytes(json));

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidGlobals, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
    }

    /// <summary>The globals size bound applies before parsing or replacing the existing bytes.</summary>
    [Fact]
    public async Task OversizeGlobalsDocumentRefusesWithoutWriting()
    {
        using ScriptCatalogFixture fixture = new();
        byte[] bytes = new byte[UserScriptCatalog.MaximumGlobalsBytes + 1];
        string path = fixture.Workspace.Write("user/script-globals.json", bytes);

        UserScriptCatalogResult result = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult save = await fixture.Catalog.SaveGlobalsAsync(new([], 0), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.TooLarge, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.Equal(UserScriptStoreFailure.TooLarge, Assert.IsType<UserScriptCatalogResult.Refused>(save).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
    }

    /// <summary>A corrupt approval document refuses the entire catalog, including an empty library.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task FailedApprovalReadNeverReturnsPartialApprovedRows(int count)
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(count);
        _ = fixture.Workspace.Write("user/script-approvals.json", Encoding.UTF8.GetBytes("{\"schemaVersion\":99,\"approvedSha256\":[]}"));

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult save = await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken);
        UserScriptApprovalResult approval = await fixture.Catalog.SetApprovalAsync(new string('a', 64), true, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, Assert.IsType<UserScriptCatalogResult.Refused>(save).Failure);
        Assert.Equal(new UserScriptApprovalResult(false, UserScriptStoreFailure.InvalidApprovalDocument), approval);
    }

    /// <summary>A tampered version cannot be listed as a verified entry or removed through an unchecked path.</summary>
    [Fact]
    public async Task TamperedVersionRefusesWholeCatalog()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        _ = fixture.Workspace.Write(Path.Combine("user", "scripts", script.Name, script.Sha256), [9]);

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult remove = await fixture.Catalog.RemoveAsync(script, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.HashMismatch, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
        Assert.Equal(UserScriptStoreFailure.HashMismatch, Assert.IsType<UserScriptCatalogResult.Refused>(remove).Failure);
    }

    /// <summary>A linked stored version is refused even when its external target matches the exact hash.</summary>
    [Fact]
    public async Task LinkedVersionCannotBeReadOrRemoved()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptIdentity script = await fixture.ImportAsync();
        string target = fixture.Workspace.Write("outside.py", [1]);
        string path = fixture.Workspace.PathFor(Path.Combine("user", "scripts", script.Name, script.Sha256));
        File.Delete(path);
        _ = File.CreateSymbolicLink(path, target);

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult remove = await fixture.Catalog.RemoveAsync(script, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
        Assert.Equal(UserScriptStoreFailure.UnsafePath, Assert.IsType<UserScriptCatalogResult.Refused>(remove).Failure);
        byte[] retained = await ScriptCatalogFixture.ReadBytesAsync(target);
        Assert.Equal<byte>([1], retained);
        Assert.NotNull(new FileInfo(path).LinkTarget);
    }

    /// <summary>A linked globals document cannot redirect either a read or an atomic replacement outside the user folder.</summary>
    [Fact]
    public async Task LinkedGlobalsDocumentNeverTouchesTarget()
    {
        using ScriptCatalogFixture fixture = new();
        byte[] bytes = Encoding.UTF8.GetBytes("{\"schemaVersion\":1,\"entries\":[]}");
        string target = fixture.Workspace.Write("outside.json", bytes);
        _ = Directory.CreateDirectory(fixture.Workspace.PathFor("user"));
        _ = File.CreateSymbolicLink(fixture.Workspace.PathFor("user/script-globals.json"), target);

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult save = await fixture.Catalog.SaveGlobalsAsync(new([], 0), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
        Assert.Equal(UserScriptStoreFailure.UnsafePath, Assert.IsType<UserScriptCatalogResult.Refused>(save).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(target));
    }

    /// <summary>A malformed revision ledger fails closed instead of resetting the counter and admitting an old edit.</summary>
    [Fact]
    public async Task CorruptRevisionNeverResetsToZero()
    {
        using ScriptCatalogFixture fixture = new();
        _ = fixture.Workspace.Write("user/script-revision.json", Encoding.UTF8.GetBytes("{\"schemaVersion\":2,\"revision\":1}"));

        UserScriptCatalogResult read = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(read).Failure);
    }

    /// <summary>Failure after temp flush and before replace leaves the entire old document readable after restart.</summary>
    [Fact]
    public async Task FailureBetweenTempWriteAndReplacePreservesOldGlobals()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json"));
        UserScriptCatalog crashing = fixture.CreateCatalog(cancellationToken =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.NotEmpty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), ".script-globals.json.*.tmp"));
            throw new IOException("Injected failure after temp flush and before replacement.");
        });

        UserScriptCatalogResult result = await crashing.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot restarted = await ScriptCatalogFixture.ReadAsync(fixture.CreateCatalog());

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, restarted.Globals);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json")));
        Assert.True(restarted.Revision > before.Revision);
        Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), "*.tmp"));
    }
}
