// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Imported source and approval storage tests using isolated filesystem fixtures.</summary>
public sealed partial class UserScriptStoreTests
{
    /// <summary>Import does not reinterpret a source with another language or executable extension.</summary>
    [Theory]
    [InlineData("source.exe")]
    [InlineData("source.ps1")]
    public async Task SourceExtensionMustMatchImportedLanguage(string sourceName)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.Write(sourceName, [1]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidName, result.Failure);
        Assert.False(Directory.Exists(workspace.PathFor("user")));
    }

    /// <summary>Import owns a copy, supports idempotence and retains multiple exact versions per name.</summary>
    [Theory]
    [InlineData("script.py")]
    [InlineData("script.ps1")]
    public async Task ImportCopiesAndReadsExactVersions(string name)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.Write("source" + Path.GetExtension(name), [1, 2, 3]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult first = await library.ImportAsync(name, source, TestContext.Current.CancellationToken);
        UserScriptLibraryResult repeated = await library.ImportAsync(name, source, TestContext.Current.CancellationToken);
        _ = workspace.Write("source" + Path.GetExtension(name), [4, 5]);
        UserScriptLibraryResult second = await library.ImportAsync(name, source, TestContext.Current.CancellationToken);
        UserScriptLibraryResult original = await library.ReadAsync(Assert.IsType<UserScriptIdentity>(first.Identity), TestContext.Current.CancellationToken);

        Assert.Null(first.Failure);
        Assert.Equal(first.Identity, repeated.Identity);
        Assert.NotEqual(first.Identity, second.Identity);
        Assert.Equal([1, 2, 3], original.Bytes.ToArray());
        Assert.Equal([4, 5], second.Bytes.ToArray());
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("user"), "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Unsupported extensions, path segments and reserved helper/device names are refused.</summary>
    [Theory]
    [InlineData("../script.py")]
    [InlineData("dir/script.py")]
    [InlineData("dir\\script.py")]
    [InlineData("script.exe")]
    [InlineData("nfc_script.py")]
    [InlineData("CON.py")]
    [InlineData("script.py:stream")]
    [InlineData("")]
    public async Task InvalidImportNamesAreRefused(string name)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.Write("source.py", [1]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync(name, source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidName, result.Failure);
        Assert.Null(result.Identity);
        Assert.True(result.Bytes.IsEmpty);
        Assert.False(Directory.Exists(workspace.PathFor("user")));
    }

    /// <summary>Case-only aliases are rejected on case-sensitive and case-insensitive filesystems.</summary>
    [Fact]
    public async Task CaseOnlyNameConflictIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.Write("source.py", [1]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        _ = await library.ImportAsync("Script.py", source, TestContext.Current.CancellationToken);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.NameCaseConflict, result.Failure);
    }

    /// <summary>The one-MiB source bound is checked before import writes anything.</summary>
    [Fact]
    public async Task OversizedSourceIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.Write("source.py", new byte[UserScriptStorageLimits.MaximumSourceBytes + 1]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.TooLarge, result.Failure);
        Assert.False(Directory.Exists(workspace.PathFor("user")));
    }

    /// <summary>The declared maximum source size is inclusive.</summary>
    [Fact]
    public async Task SourceAtSizeLimitIsAccepted()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        byte[] bytes = new byte[UserScriptStorageLimits.MaximumSourceBytes];
        string source = workspace.Write("source.py", bytes);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Null(result.Failure);
        Assert.Equal(bytes, result.Bytes.ToArray());
    }

    /// <summary>A directory cannot be imported as source even with a supported extension.</summary>
    [Fact]
    public async Task NonRegularSourceIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.PathFor("source.py");
        _ = Directory.CreateDirectory(source);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, result.Failure);
        Assert.False(Directory.Exists(workspace.PathFor("user")));
    }

    /// <summary>A tampered stored version cannot be read or overwritten by a repeat import.</summary>
    [Fact]
    public async Task HashMismatchOnReadAndReimportPreservesTamperedFile()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string source = workspace.Write("source.py", [1]);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptLibraryResult imported = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);
        UserScriptIdentity identity = Assert.IsType<UserScriptIdentity>(imported.Identity);
        string relative = Path.Combine("user", "scripts", identity.Name, identity.Sha256);
        _ = workspace.Write(relative, [9]);

        UserScriptLibraryResult read = await library.ReadAsync(identity, TestContext.Current.CancellationToken);
        UserScriptLibraryResult repeat = await library.ImportAsync("script.py", source, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.HashMismatch, read.Failure);
        Assert.Equal(UserScriptStoreFailure.HashMismatch, repeat.Failure);
        Assert.Equal([9], await ReadBytesAsync(workspace.PathFor(relative)));
    }

    /// <summary>An absent version is a typed refusal without partial source bytes.</summary>
    [Fact]
    public async Task MissingVersionIsTyped()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ReadAsync(new("missing.py", new string('a', 64)), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.NotFound, result.Failure);
        Assert.True(result.Bytes.IsEmpty);
    }

    private static async Task<byte[]> ReadBytesAsync(string path)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using MemoryStream bytes = new();
        await stream.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        return bytes.ToArray();
    }

    private static string Hash(char digit)
    {
        return new string(digit, 64);
    }

    private static string ApprovalJson(params string[] hashes)
    {
        return "{\"schemaVersion\":1,\"approvedSha256\":[" + string.Join(',', hashes.Select(hash => "\"" + hash + "\"")) + "]}";
    }

    private static void WriteApprovals(TempWorkspace workspace, string json)
    {
        _ = workspace.Write("user/script-approvals.json", Encoding.UTF8.GetBytes(json));
    }
}
