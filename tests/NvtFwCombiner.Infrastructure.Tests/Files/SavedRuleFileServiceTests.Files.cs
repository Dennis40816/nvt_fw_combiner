using System.ComponentModel;
using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

public sealed partial class SavedRuleFileServiceTests
{
    /// <summary>Legacy JSON versions are rebuild-only and opening never rewrites their bytes.</summary>
    [Theory]
    [InlineData("1.0")]
    [InlineData("2.0")]
    public async Task LegacyFormatsRequireRebuildWithoutMutation(string version)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] original = Encoding.UTF8.GetBytes("{\"schemaVersion\":\"" + version + "\"}");
        string path = workspace.Write("legacy.json", original);

        SavedRuleFileResult result = await Service(workspace).OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.RebuildRequired, result.Status);
        Assert.Equal(SavedRuleFileMigrationNotice.RebuildRequired, result.MigrationNotice);
        Assert.Null(result.Session);
        Assert.NotNull(result.ObservedRevision?.ContentHash);
        Assert.Equal(original, await Bytes(path));
    }

    /// <summary>A newer YAML schema has a typed refusal and leaves the file intact.</summary>
    [Fact]
    public async Task NewerSchemaIsRefusedWithoutMutation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] original = Encoding.UTF8.GetBytes(Text.Replace("schema-version: 1", "schema-version: 2147483647", StringComparison.Ordinal));
        string path = workspace.Write("newer.yaml", original);

        SavedRuleFileResult result = await Service(workspace).OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.NewerSchemaVersion, result.Status);
        Assert.Null(result.Session);
        Assert.Equal(original, await Bytes(path));
    }

    /// <summary>Unicode names remain independent from the declared rule identity.</summary>
    [Fact]
    public async Task UnicodePathRoundTrips()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession created = Success(service.Create(Text));
        string path = workspace.PathFor("\u898f\u5247-\u03b1.yaml");

        SavedRuleFileSession saved = Success(await service.SaveAsAsync(created, path, TestContext.Current.CancellationToken));
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));

        Assert.Equal(saved, opened);
    }

    /// <summary>Read-only destinations are refused even on systems where rename could replace them.</summary>
    [Fact]
    public async Task ReadOnlyFileIsPreserved()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        FileAttributes attributes = File.GetAttributes(path);
        File.SetAttributes(path, attributes | FileAttributes.ReadOnly);
        try
        {
            SavedRuleFileResult result = await service.SaveAsync(Success(service.Edit(opened, EditedText)), TestContext.Current.CancellationToken);

            Assert.Equal(SavedRuleFileStatus.AccessDenied, result.Status);
            Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(path));
        }
        finally
        {
            File.SetAttributes(path, attributes);
        }
    }

    /// <summary>Missing files, missing parents, device components and excessive names have typed refusals.</summary>
    [Theory]
    [InlineData("missing.yaml", SavedRuleFileStatus.NotFound)]
    [InlineData("missing/rule.yaml", SavedRuleFileStatus.DirectoryMissing)]
    [InlineData("CON.yaml", SavedRuleFileStatus.InvalidPath)]
    [InlineData("NUL/child.yaml", SavedRuleFileStatus.InvalidPath)]
    [InlineData("COM1.yaml", SavedRuleFileStatus.InvalidPath)]
    public async Task UnsafeOrMissingPathsAreRefused(string relativePath, SavedRuleFileStatus expected)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);

        SavedRuleFileResult result = await service.OpenAsync(workspace.PathFor(relativePath), TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
        Assert.Empty(Directory.GetFiles(workspace.Root));
    }

    /// <summary>A path with an unsupported component is refused before touching disk.</summary>
    [Fact]
    public async Task LongPathIsTypedAndDoesNotCreateParents()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        string path = workspace.PathFor(new string('x', 256) + ".yaml");

        SavedRuleFileResult result = await service.SaveAsAsync(Success(service.Create(Text)), path, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.PathTooLong, result.Status);
        Assert.Empty(Directory.GetFiles(workspace.Root));
        Assert.Empty(Directory.GetDirectories(workspace.Root));
    }

    /// <summary>A missing save destination directory is not implicitly created.</summary>
    [Fact]
    public async Task SaveAsDoesNotCreateMissingFolder()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);

        SavedRuleFileResult result = await service.SaveAsAsync(Success(service.Create(Text)), workspace.PathFor("missing/rule.yaml"), TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.DirectoryMissing, result.Status);
        Assert.Empty(Directory.GetDirectories(workspace.Root));
    }

    /// <summary>Another program may keep its shared read/write handle open while the service reads.</summary>
    [Fact]
    public async Task OpenSupportsSharedEditorHandles()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        using FileStream editor = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);

        SavedRuleFileSession opened = Success(await Service(workspace).OpenAsync(path, TestContext.Current.CancellationToken));

        Assert.Equal("demo-rule", opened.Document.RuleId);
        Assert.True(editor.CanWrite);
    }

    /// <summary>Read size is bounded before parsing; no partial document is admitted.</summary>
    [Fact]
    public async Task OversizedFileIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("large.yaml", new byte[SavedRuleDocumentStorage.MaximumRuleFileBytes + 1]);

        SavedRuleFileResult result = await Service(workspace).OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.TooLarge, result.Status);
        Assert.Null(result.Session);
    }

    /// <summary>Strict UTF-8 refuses a BOM and malformed byte sequences.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidEncodingIsRefused(bool bom)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] bytes = bom ? [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(Text)] : [0xFF];
        string path = workspace.Write("rule.yaml", bytes);

        SavedRuleFileResult result = await Service(workspace).OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.InvalidEncoding, result.Status);
        Assert.Equal(bytes, await Bytes(path));
    }

    /// <summary>Expected filesystem failures propagate as typed outcomes without replacing old bytes.</summary>
    [Theory]
    [InlineData(0, SavedRuleFileStatus.AccessDenied)]
    [InlineData(1, SavedRuleFileStatus.DiskFull)]
    [InlineData(2, SavedRuleFileStatus.PathTooLong)]
    [InlineData(3, SavedRuleFileStatus.IoFailure)]
    [InlineData(4, SavedRuleFileStatus.DirectoryMissing)]
    [InlineData(5, SavedRuleFileStatus.InvalidPath)]
    public async Task WriteFailuresAreTypedAndPreserveDisk(int failure, SavedRuleFileStatus expected)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleFileStorageSeams seams = new(_ => throw FileFailure(failure));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace, seams);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));

        SavedRuleFileResult result = await service.SaveAsync(Success(service.Edit(opened, EditedText)), TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
        Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(workspace.Root)));
    }

    /// <summary>Real links are refused; machines without link rights still exercise fail-closed path admission.</summary>
    [Fact]
    public async Task LinkRefusalHandlesUnavailableCreationPrivilegeWithoutSkip()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string original = workspace.Write("original.yaml", Encoding.UTF8.GetBytes(Text));
        string link = workspace.PathFor("link.yaml");
        string reference = LinkOrReservedPath(link, original, workspace.PathFor("CON.yaml"));
        SavedRuleFileStatus expected = StringComparer.Ordinal.Equals(reference, link)
            ? SavedRuleFileStatus.UnsafePath : SavedRuleFileStatus.InvalidPath;

        SavedRuleFileResult opened = await Service(workspace).OpenAsync(reference, TestContext.Current.CancellationToken);
        SavedRuleFileResult saved = await Service(workspace).SaveAsAsync(Success(Service(workspace).Create(EditedText)), reference, TestContext.Current.CancellationToken);

        Assert.Equal(expected, opened.Status);
        Assert.Equal(expected, saved.Status);
        Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(original));
    }

    /// <summary>Native Windows anchor errors retain their stable legacy HRESULT and typed filesystem cause.</summary>
    [Theory]
    [InlineData(unchecked((int)0xC0000022), 5)]
    [InlineData(unchecked((int)0xC000007F), 112)]
    [InlineData(unchecked((int)0xC0000106), 206)]
    public void WindowsAnchorCarriesNativeCauseWithoutChangingLegacyHResult(int status, int expectedNative)
    {
        IOException failure = WindowsAtomicFileWriteScope.AnchorFailureForStatus(status);

        Assert.Equal(unchecked((int)0x80131620), failure.HResult);
        Assert.Equal(expectedNative, Assert.IsType<Win32Exception>(failure.InnerException).NativeErrorCode);
    }

    private static string LinkOrReservedPath(string link, string target, string fallback)
    {
        try
        {
            _ = File.CreateSymbolicLink(link, target);
            return link;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or PlatformNotSupportedException or IOException)
        {
            TestContext.Current.TestOutputHelper?.WriteLine("Link creation unavailable: {0}. Link-specific coverage requires a capable host; reserved-path refusal is still checked.", exception.GetType().Name);
            return fallback;
        }
    }

    private static Exception FileFailure(int failure)
    {
        return failure switch
        {
            0 => new UnauthorizedAccessException("Synthetic access denial."),
            1 => new IOException("Synthetic full disk.", new Win32Exception(OperatingSystem.IsWindows() ? 112 : 28)),
            2 => new PathTooLongException("Synthetic path limit."),
            3 => new IOException("Synthetic IO failure."),
            4 => new DirectoryNotFoundException("Synthetic missing parent."),
            5 => new ArgumentException("Synthetic malformed path."),
            _ => throw new ArgumentOutOfRangeException(nameof(failure)),
        };
    }
}
