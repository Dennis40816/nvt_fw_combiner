using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Checks raw editor snapshots and non-destructive exports.</summary>
public sealed class RawBinaryEditorFileSessionTests
{
    /// <summary>Neither the loaded file nor another existing BIN can be replaced.</summary>
    [Fact]
    public async Task SaveAsAfterInsertRejectsSourceAndExistingTarget()
    {
        using var workspace = TempWorkspace.Create("hex-save-conflicts");
        string source = workspace.Write("source.bin", [0x10, 0x20]);
        string target = workspace.Write("target.bin", [0x30, 0x40]);
        var editor = new RawBinaryEditorSession();
        var files = new RawBinaryEditorFileSession(editor);
        CancellationToken token = TestContext.Current.CancellationToken;
        Assert.True((await files.LoadAsync(source, token)).Succeeded);
        Assert.True(editor.InsertZeroAfter("0x0").Succeeded);

        RawBinaryEditorFileResult same = await files.SaveAsAsync(source, token);
        RawBinaryEditorFileResult existing = await files.SaveAsAsync(target, token);

        Assert.Equal(RawBinaryEditorIssueCode.SourcePathReadOnly, same.Issue?.Code);
        Assert.Equal(RawBinaryEditorIssueCode.OutputAlreadyExists, existing.Issue?.Code);
        Assert.Equal([0x10, 0x20], File.ReadAllBytes(source));
        Assert.Equal([0x30, 0x40], File.ReadAllBytes(target));
    }

    /// <summary>Equal history depths can represent different working bytes.</summary>
    [Fact]
    public async Task SearchAfterUndoAndDifferentEditUsesCurrentBytes()
    {
        var editor = new RawBinaryEditorSession();
        var files = new RawBinaryEditorFileSession(editor);
        _ = editor.Load([0x00]);
        Assert.True(editor.OverwriteByte("0x0", "41").Succeeded);
        RawBinaryEditorSearchResult first = await files.FindAsciiAsync("A", 0, TestContext.Current.CancellationToken);
        Assert.True(first.Succeeded);
        Assert.Equal(0, first.Address);

        Assert.True(editor.Undo().Succeeded);
        Assert.True(editor.OverwriteByte("0x0", "42").Succeeded);
        RawBinaryEditorSearchResult next = await files.FindAsciiAsync("A", 0, TestContext.Current.CancellationToken);
        Assert.Equal(RawBinaryEditorIssueCode.AsciiTextNotFound, next.Issue?.Code);
    }
}
