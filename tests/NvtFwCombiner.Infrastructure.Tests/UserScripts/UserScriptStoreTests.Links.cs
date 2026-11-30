// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Link/reparse refusal with valid targets, so parser failures cannot disguise missing guards.</summary>
public sealed partial class UserScriptStoreTests
{
    /// <summary>A linked stored version is refused even when its target has the correct expected hash.</summary>
    [Fact]
    public async Task LinkedStoredVersionIsRefusedOnRead()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string source = workspace.Write("source.py", [1]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptLibraryResult imported = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);
        UserScriptIdentity identity = Assert.IsType<UserScriptIdentity>(imported.Identity);
        string stored = workspace.PathFor(Path.Combine("user", "scripts", identity.Name, identity.Sha256));
        File.Delete(stored);
        CreateLinkOrSkip(() => File.CreateSymbolicLink(stored, source));

        UserScriptLibraryResult result = await library.ReadAsync(identity, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, result.Failure);
        Assert.Equal([1], await ReadBytesAsync(source));
    }

    /// <summary>A linked import is refused even when its target contains valid script bytes.</summary>
    [Fact]
    public async Task LinkedImportIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string source = workspace.Write("source.py", [1]);
        string link = workspace.PathFor("linked.py");
        CreateLinkOrSkip(() => File.CreateSymbolicLink(link, source));
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", link, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, result.Failure);
        Assert.Equal([1], await ReadBytesAsync(source));
    }

    /// <summary>A linked user directory is refused without creating scripts in its target.</summary>
    [Fact]
    public async Task LinkedUserDirectoryIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string source = workspace.Write("source.py", [1]);
        string target = workspace.PathFor("target");
        _ = Directory.CreateDirectory(target);
        string link = workspace.PathFor("user");
        CreateLinkOrSkip(() => Directory.CreateSymbolicLink(link, target));
        UserScriptLibrary library = new(link, TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, result.Failure);
        Assert.Empty(Directory.EnumerateFileSystemEntries(target));
    }

    /// <summary>A valid approval document behind a link never grants approval or receives writes.</summary>
    [Fact]
    public async Task LinkedApprovalFileIsNotApproved()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string json = ApprovalJson(Hash('a'));
        string target = workspace.Write("target.json", System.Text.Encoding.UTF8.GetBytes(json));
        _ = Directory.CreateDirectory(workspace.PathFor("user"));
        CreateLinkOrSkip(() => File.CreateSymbolicLink(workspace.PathFor("user/script-approvals.json"), target));
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalResult read = await store.ReadApprovalAsync(Hash('a'), TestContext.Current.CancellationToken);
        UserScriptApprovalResult write = await store.SetApprovalAsync(Hash('b'), true, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, read.Failure);
        Assert.False(read.Approved);
        Assert.Equal(UserScriptStoreFailure.UnsafePath, write.Failure);
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(json), await ReadBytesAsync(target));
    }

    private static void CreateLinkOrSkip(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("Link creation requires platform permission; skipped link evidence remains an activation gap.");
        }
    }
}
