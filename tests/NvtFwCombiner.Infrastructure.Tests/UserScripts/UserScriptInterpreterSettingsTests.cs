// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Interpreter document reads retain strict admission, cancellation and lost-revision protection.</summary>
public sealed class UserScriptInterpreterSettingsTests
{
    /// <summary>An uninitialized store selects platform discovery without creating settings or a revision document.</summary>
    [Fact]
    public async Task MissingSettingsUseDiscoveryWithoutReservingARevision()
    {
        using ScriptCatalogFixture fixture = new();

        UserScriptInterpreterSettingsResult.Ready result = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));

        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(new(), 0), result);
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-revision.json")));
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-interpreters.json")));
    }

    /// <summary>Independent catalog instances read the same complete language-level settings and revision.</summary>
    [Fact]
    public async Task PersistedSettingsCanBeReadAfterReopeningTheCatalog()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptInterpreterSettings settings = new(fixture.Workspace.PathFor("python"), fixture.Workspace.PathFor("powershell"));
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, settings);

        UserScriptInterpreterSettingsResult.Ready result = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await fixture.CreateCatalog().ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));

        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(settings, 1), result);
        Assert.Equal(result, await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown, duplicate, missing and malformed fields are refused without replacing their evidence.</summary>
    [Theory]
    [InlineData("not json", UserScriptStoreFailure.Unavailable)]
    [InlineData("null", UserScriptStoreFailure.Unavailable)]
    [InlineData("{}", UserScriptStoreFailure.Unavailable)]
    [InlineData("{\"schemaVersion\":2,\"pythonPath\":null,\"powerShellPath\":null}", UserScriptStoreFailure.Unavailable)]
    [InlineData("{\"schemaVersion\":1,\"pythonPath\":null}", UserScriptStoreFailure.Unavailable)]
    [InlineData("{\"schemaVersion\":1,\"pythonPath\":null,\"powerShellPath\":null,\"extra\":0}", UserScriptStoreFailure.Unavailable)]
    [InlineData("{\"schemaVersion\":1,\"pythonPath\":null,\"pythonPath\":null,\"powerShellPath\":null}", UserScriptStoreFailure.Unavailable)]
    [InlineData("{\"schemaVersion\":1,\"pythonPath\":42,\"powerShellPath\":null}", UserScriptStoreFailure.Unavailable)]
    [InlineData("{\"schemaVersion\":1,\"pythonPath\":\"python\",\"powerShellPath\":null}", UserScriptStoreFailure.InvalidInterpreterPath)]
    [InlineData("{\"schemaVersion\":1,\"pythonPath\":null,\"powerShellPath\":\"\"}", UserScriptStoreFailure.InvalidInterpreterPath)]
    public async Task InvalidSettingsRemainPreserved(string json, UserScriptStoreFailure failure)
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        string path = fixture.Workspace.Write("user/script-interpreters.json", bytes);
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json"));

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken);
        UserScriptCatalogResult catalog = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);

        Assert.Equal(failure, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(catalog).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json")));
    }

    /// <summary>The interpreter settings document has the same one-MiB bound as the globals document.</summary>
    [Fact]
    public async Task OversizedSettingsRemainPreserved()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        byte[] bytes = new byte[UserScriptCatalog.MaximumInterpreterSettingsBytes + 1];
        string path = fixture.Workspace.Write("user/script-interpreters.json", bytes);

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.TooLarge, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
    }

    /// <summary>Even all-null stored settings prove that a missing revision cannot mean a new store.</summary>
    [Fact]
    public async Task InterpreterSettingsPreventResettingAMissingRevision()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        string revisionPath = fixture.Workspace.PathFor("user/script-revision.json");
        File.Delete(revisionPath);
        string settingsPath = fixture.Workspace.PathFor("user/script-interpreters.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(settingsPath);
        UserScriptCatalog reopened = fixture.CreateCatalog();

        UserScriptInterpreterSettingsResult result = await reopened.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken);
        UserScriptCatalogResult catalog = await reopened.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptCatalogResult reset = await reopened.SaveGlobalsAsync(new([], 0), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(catalog).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(reset).Failure);
        Assert.False(File.Exists(revisionPath));
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(settingsPath));
    }

    /// <summary>Cancellation before a read does not create the store directory.</summary>
    [Fact]
    public async Task CancelledSettingsReadCreatesNoStore()
    {
        using ScriptCatalogFixture fixture = new();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.ReadInterpreterSettingsAsync(cancellation.Token);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.False(Directory.Exists(fixture.Workspace.PathFor("user")));
    }

    /// <summary>A read waiting for the shared store lock observes cancellation without changing stored settings.</summary>
    [Fact]
    public async Task SettingsReadWaitingForCustodyCanBeCancelled()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        using CancellationTokenSource cancellation = new();
        UserScriptUserFolder folder = new(fixture.Workspace.PathFor("user"), TimeProvider.System);
        string path = fixture.Workspace.PathFor("user/script-interpreters.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(path);
        UserScriptInterpreterSettingsResult result;

        using (FileStream custody = await folder.LockAsync(TestContext.Current.CancellationToken))
        {
            Task<UserScriptInterpreterSettingsResult> pending = fixture.Catalog.ReadInterpreterSettingsAsync(cancellation.Token).AsTask();
            cancellation.Cancel();
            result = await pending;
        }

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
    }
}
