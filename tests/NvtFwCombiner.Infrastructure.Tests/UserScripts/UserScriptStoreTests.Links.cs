// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Diagnostics;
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

    /// <summary>A source outside the user folder is still checked up to the drive root.</summary>
    [Fact]
    public async Task ImportSourceBelowAJunctionOutsideTheUserDirectoryIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string target = workspace.PathFor("target");
        _ = Directory.CreateDirectory(target);
        _ = workspace.Write(Path.Combine("target", "source.py"), [1]);
        CreateJunction(workspace.PathFor("alias"), target);
        UserScriptLibrary library = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py",
            workspace.PathFor(Path.Combine("alias", "source.py")), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, result.Failure);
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

    /// <summary>A junction above the user folder, such as a redirected AppData, does not refuse reads or runs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task JunctionAboveUserDirectoryStillReadsAndPreparesRun(bool imported)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string real = workspace.PathFor("real");
        _ = Directory.CreateDirectory(real);
        UserScriptIdentity? identity = null;
        if (imported)
        {
            UserScriptLibrary direct = new(Path.Combine(real, "user"), TimeProvider.System);
            UserScriptLibraryResult saved = await direct.ImportAsync("script.py", workspace.Write("source.py", [1]),
                TestContext.Current.CancellationToken);
            identity = Assert.IsType<UserScriptIdentity>(saved.Identity);
        }

        string alias = workspace.PathFor("alias");
        CreateJunction(alias, real);
        string userDirectory = Path.Combine(alias, "user");
        UserScriptCatalog catalog = new(userDirectory,
            new UserScriptCatalogSeams(TimeProvider.System, (_, _) => ValueTask.FromResult<ImmutableArray<UserScriptRule>>([]),
                (_, _) => ValueTask.FromResult<string?>("1.0")),
            new UserScriptInterpreterResolver(false, workspace.PathFor));

        UserScriptRunPreparationResult run = await catalog.PrepareRunAsync(new(), TestContext.Current.CancellationToken);

        _ = Assert.IsType<UserScriptRunPreparationResult.Ready>(run);
        if (identity is not null)
        {
            UserScriptLibraryResult read = await new UserScriptLibrary(userDirectory, TimeProvider.System)
                .ReadAsync(identity, TestContext.Current.CancellationToken);
            Assert.Null(read.Failure);
            Assert.Equal([1], read.Bytes.ToArray());
        }
    }

    /// <summary>A junction inside the user folder is still refused when the folder also sits below a junction.</summary>
    [Fact]
    public async Task JunctionInsideUserDirectoryIsRefusedBelowALinkedAncestor()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-links");
        string real = workspace.PathFor("real");
        _ = Directory.CreateDirectory(Path.Combine(real, "user"));
        string target = workspace.PathFor("target");
        _ = Directory.CreateDirectory(target);
        CreateJunction(Path.Combine(real, "user", "scripts"), target);
        string alias = workspace.PathFor("alias");
        CreateJunction(alias, real);
        UserScriptLibrary library = new(Path.Combine(alias, "user"), TimeProvider.System);

        UserScriptLibraryResult result = await library.ImportAsync("script.py", workspace.Write("source.py", [1]),
            TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.UnsafePath, result.Failure);
        Assert.Empty(Directory.EnumerateFileSystemEntries(target));
    }

    private static void CreateJunction(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            CreateLinkOrSkip(() => Directory.CreateSymbolicLink(link, target));
            return;
        }

        // A junction needs no privilege, so this case never skips on Windows.
        using Process process = Process.Start(new ProcessStartInfo("cmd.exe", ["/d", "/c", "mklink", "/J", link, target])
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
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
