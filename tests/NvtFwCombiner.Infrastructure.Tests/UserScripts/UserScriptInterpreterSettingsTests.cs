// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Interpreter settings retain atomic persistence, strict admission, cancellation and lost-revision protection.</summary>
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
        ArgumentNullException.ThrowIfNull(json);
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        string path = fixture.Workspace.Write("user/script-interpreters.json", bytes);
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json"));

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken);
        UserScriptCatalogResult catalog = await fixture.Catalog.ReadCatalogAsync([], TestContext.Current.CancellationToken);
        UserScriptInterpreterSettingsResult saved = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(), 1), TestContext.Current.CancellationToken);

        Assert.Equal(failure, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptCatalogResult.Refused>(catalog).Failure);
        Assert.Equal(failure, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(saved).Failure);
        if (failure == UserScriptStoreFailure.InvalidInterpreterPath)
        {
            UserScriptLanguage language = json.Contains("pythonPath\":null", StringComparison.Ordinal) ? UserScriptLanguage.PowerShell : UserScriptLanguage.Python;
            string rejectedPath = language == UserScriptLanguage.Python ? "python" : string.Empty;
            Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(failure) { Language = language, Path = rejectedPath }, result);
            Assert.Equal(result, saved);
            Assert.Equal(rejectedPath, Assert.IsType<UserScriptCatalogResult.Refused>(catalog).Subject);
            Assert.Equal(language, Assert.IsType<UserScriptCatalogResult.Refused>(catalog).Language);
        }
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
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json"));

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken);
        UserScriptInterpreterSettingsResult saved = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(), 1), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.TooLarge, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(UserScriptStoreFailure.TooLarge, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(saved).Failure);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json")));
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
        UserScriptInterpreterSettingsResult saved = await reopened.SaveInterpreterSettingsAsync(
            new(new(), 0), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(result).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(catalog).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptCatalogResult.Refused>(reset).Failure);
        Assert.Equal(UserScriptStoreFailure.Unavailable, Assert.IsType<UserScriptInterpreterSettingsResult.Refused>(saved).Failure);
        Assert.False(File.Exists(revisionPath));
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(settingsPath));
    }

    /// <summary>A corrupt revision cannot be replaced or bypassed by a valid interpreter settings edit.</summary>
    [Theory]
    [InlineData("not json")]
    [InlineData("{\"schemaVersion\":1,\"revision\":0}")]
    [InlineData("{\"schemaVersion\":2,\"revision\":1}")]
    public async Task CorruptRevisionPreventsSettingsSave(string json)
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        byte[] revision = Encoding.UTF8.GetBytes(json);
        string revisionPath = fixture.Workspace.Write("user/script-revision.json", revision);
        string path = fixture.Workspace.PathFor("user/script-interpreters.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(path);

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(PythonPath: fixture.Workspace.PathFor("python")), 1), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable), result);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(revisionPath));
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

    /// <summary>Saving both language paths reopens the complete persisted receipt.</summary>
    [Fact]
    public async Task SavedSettingsSurviveReopening()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptInterpreterSettings settings = new(fixture.Workspace.PathFor("python"), fixture.Workspace.PathFor("powershell"));

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(settings, 0), TestContext.Current.CancellationToken);
        UserScriptInterpreterSettingsResult reopened = await fixture.CreateCatalog().ReadInterpreterSettingsAsync(
            TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(settings, 1), result);
        Assert.Equal(result, reopened);
    }

    /// <summary>Saving null paths replaces both stored paths and restores platform discovery after reopening.</summary>
    [Fact]
    public async Task NullPathsReplaceSavedSettings()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace,
            new(fixture.Workspace.PathFor("python"), fixture.Workspace.PathFor("powershell")));

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(), 1), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(new(), 2), result);
        Assert.Equal(result, await fixture.CreateCatalog().ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A stale edit from another instance cannot overwrite either the settings or revision document.</summary>
    [Fact]
    public async Task StaleSettingsAcrossInstancesPreserveBothDocuments()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalog second = fixture.CreateCatalog();
        UserScriptInterpreterSettingsResult.Ready before = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await second.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        UserScriptInterpreterSettingsResult saved = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(PythonPath: fixture.Workspace.PathFor("python")), before.Revision), TestContext.Current.CancellationToken);
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(saved);
        string path = fixture.Workspace.PathFor("user/script-interpreters.json");
        string revisionPath = fixture.Workspace.PathFor("user/script-revision.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(path);
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(revisionPath);

        UserScriptInterpreterSettingsResult result = await second.SaveInterpreterSettingsAsync(
            new(new(), before.Revision), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.StaleRevision), result);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(revisionPath));
        Assert.Equal(saved, await second.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid replacement paths are refused before creating a store or reserving a revision.</summary>
    [Theory]
    [InlineData("python", null)]
    [InlineData(null, "powershell")]
    [InlineData("", null)]
    [InlineData(null, " ")]
    public async Task InvalidReplacementPathsCreateNoStore(string? pythonPath, string? powerShellPath)
    {
        using ScriptCatalogFixture fixture = new();

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(pythonPath, powerShellPath), 0), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.InvalidInterpreterPath)
        {
            Language = pythonPath is null ? UserScriptLanguage.PowerShell : UserScriptLanguage.Python,
            Path = pythonPath ?? powerShellPath,
        }, result);
        Assert.False(Directory.Exists(fixture.Workspace.PathFor("user")));
    }

    /// <summary>Oversized replacement JSON cannot reserve a revision or create an unreadable settings document.</summary>
    [Fact]
    public async Task OversizedReplacementCreatesNoStore()
    {
        using ScriptCatalogFixture fixture = new();
        string path = fixture.Workspace.PathFor(new string('p', UserScriptCatalog.MaximumInterpreterSettingsBytes));

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(PythonPath: path), 0), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.TooLarge), result);
        Assert.False(Directory.Exists(fixture.Workspace.PathFor("user")));
    }

    /// <summary>Saving language settings invalidates old global edits without rewriting global rows.</summary>
    [Fact]
    public async Task SettingsSaveSharesRevisionWithoutChangingGlobals()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        string globalsPath = fixture.Workspace.PathFor("user/script-globals.json");
        byte[] globals = await ScriptCatalogFixture.ReadBytesAsync(globalsPath);

        UserScriptInterpreterSettingsResult saved = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(PythonPath: fixture.Workspace.PathFor("python")), before.Revision), TestContext.Current.CancellationToken);
        UserScriptCatalogResult stale = await fixture.CreateCatalog().SaveGlobalsAsync(
            new([], before.Revision), TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot after = await fixture.ReadAsync();

        Assert.Equal(before.Revision + 1, Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(saved).Revision);
        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptCatalogResult.Refused>(stale).Failure);
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, after.Globals);
        Assert.Equal(globals, await ScriptCatalogFixture.ReadBytesAsync(globalsPath));
    }

    /// <summary>A global mutation also invalidates an interpreter edit read from the same shared revision.</summary>
    [Fact]
    public async Task GlobalMutationMakesInterpreterEditStale()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptInterpreterSettingsResult.Ready before = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        UserScriptCatalogSnapshot globals = Assert.IsType<UserScriptCatalogResult.Ready>(await fixture.Catalog.SaveGlobalsAsync(
            new([], before.Revision), TestContext.Current.CancellationToken)).Snapshot;
        string revisionPath = fixture.Workspace.PathFor("user/script-revision.json");
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(revisionPath);

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(), before.Revision), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.StaleRevision), result);
        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(before.Settings, globals.Revision),
            await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-interpreters.json")));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(revisionPath));
    }

    /// <summary>Cancellation before saving leaves a new store absent.</summary>
    [Fact]
    public async Task CancelledSettingsSaveCreatesNoStore()
    {
        using ScriptCatalogFixture fixture = new();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        UserScriptInterpreterSettingsResult result = await fixture.Catalog.SaveInterpreterSettingsAsync(
            new(new(), 0), cancellation.Token);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable), result);
        Assert.False(Directory.Exists(fixture.Workspace.PathFor("user")));
    }

    /// <summary>A save cancelled while waiting for custody cannot reserve a revision or change settings.</summary>
    [Fact]
    public async Task SettingsSaveWaitingForCustodyCanBeCancelled()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        using CancellationTokenSource cancellation = new();
        UserScriptUserFolder folder = new(fixture.Workspace.PathFor("user"), TimeProvider.System);
        string path = fixture.Workspace.PathFor("user/script-interpreters.json");
        string revisionPath = fixture.Workspace.PathFor("user/script-revision.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(path);
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(revisionPath);
        UserScriptInterpreterSettingsResult result;

        using (FileStream custody = await folder.LockAsync(TestContext.Current.CancellationToken))
        {
            Task<UserScriptInterpreterSettingsResult> pending = fixture.Catalog.SaveInterpreterSettingsAsync(
                new(new(PythonPath: fixture.Workspace.PathFor("python")), 1), cancellation.Token).AsTask();
            cancellation.Cancel();
            result = await pending;
        }

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable), result);
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(revisionPath));
    }

    /// <summary>An I/O failure after reservation preserves old settings and consumes only the reserved revision.</summary>
    [Fact]
    public async Task FailureBeforePromotionPreservesSettingsAndConsumesRevision()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        string path = fixture.Workspace.PathFor("user/script-interpreters.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(path);
        UserScriptCatalog failing = fixture.CreateCatalog(beforeInterpreterSettingsReplace: token =>
        {
            token.ThrowIfCancellationRequested();
            Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), ".script-interpreters.json.*.tmp"));
            throw new IOException("Injected failure before settings promotion.");
        });

        UserScriptInterpreterSettingsResult result = await failing.SaveInterpreterSettingsAsync(
            new(new(PythonPath: fixture.Workspace.PathFor("python")), 1), TestContext.Current.CancellationToken);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable), result);
        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(new(), 2),
            await fixture.CreateCatalog().ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), "*.tmp"));
    }

    /// <summary>Cancellation after reservation cannot stage settings and still consumes the reserved number.</summary>
    [Fact]
    public async Task CancellationBeforePromotionPreservesSettingsAndConsumesRevision()
    {
        using ScriptCatalogFixture fixture = new();
        ScriptCatalogFixture.SeedInterpreterSettings(fixture.Workspace, new());
        string path = fixture.Workspace.PathFor("user/script-interpreters.json");
        byte[] bytes = await ScriptCatalogFixture.ReadBytesAsync(path);
        using CancellationTokenSource cancellation = new();
        UserScriptCatalog cancelling = fixture.CreateCatalog(beforeInterpreterSettingsReplace: token =>
        {
            Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), ".script-interpreters.json.*.tmp"));
            cancellation.Cancel();
            return ValueTask.FromCanceled(token);
        });

        UserScriptInterpreterSettingsResult result = await cancelling.SaveInterpreterSettingsAsync(
            new(new(PythonPath: fixture.Workspace.PathFor("python")), 1), cancellation.Token);

        Assert.Equal(new UserScriptInterpreterSettingsResult.Refused(UserScriptStoreFailure.Unavailable), result);
        Assert.Equal(new UserScriptInterpreterSettingsResult.Ready(new(), 2),
            await fixture.CreateCatalog().ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        Assert.Equal(bytes, await ScriptCatalogFixture.ReadBytesAsync(path));
        Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), "*.tmp"));
    }
}
