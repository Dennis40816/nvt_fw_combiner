using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Exercises the staged v1 lifecycle through the real canonical codec and storage.</summary>
public sealed partial class SavedRuleFileServiceTests
{
    private const string Text = "schema-version: 1\nrule: \"demo-rule\"\nic: \"DEMO-IC\"\nlayout: \"flash\"\ninputs: []\npre: []\nsteps: []\npost: []\n";
    private const string EditedText = "schema-version: 1\nrule: \"demo-rule\"\nic: \"OTHER-IC\"\nlayout: \"flash\"\ninputs: []\npre: []\nsteps: []\npost: []\n";

    /// <summary>New documents need Save As and a deliberate discard before closing.</summary>
    [Fact]
    public async Task NewDocumentRequiresDestinationAndExplicitDiscard()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession session = Success(service.Create(Text));

        SavedRuleFileResult save = await service.SaveAsync(session, TestContext.Current.CancellationToken);

        Assert.True(session.IsDirty);
        Assert.Equal(SavedRuleFileStatus.RequiresSaveAs, save.Status);
        Assert.Equal(SavedRuleFileStatus.DirtyCloseRefused, service.Close(session).Status);
        Assert.Equal(SavedRuleFileStatus.Success, service.Close(session, discardChanges: true).Status);
    }

    /// <summary>Canonical UTF-8, hash, identity and bytes remain stable across open/save/save as.</summary>
    [Fact]
    public async Task CanonicalRoundTripIsByteStable()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        string firstPath = workspace.PathFor("first.yaml");
        string secondPath = workspace.PathFor("different-name.yaml");
        SavedRuleFileSession created = Success(service.Create(Text));
        SavedRuleFileSession first = Success(await service.SaveAsAsync(created, firstPath, TestContext.Current.CancellationToken));
        byte[] expected = await Bytes(firstPath);
        SavedRuleFileSession opened = Success(await service.OpenAsync(firstPath, TestContext.Current.CancellationToken));

        SavedRuleFileSession saved = Success(await service.SaveAsync(opened, TestContext.Current.CancellationToken));
        SavedRuleFileSession copy = Success(await service.SaveAsAsync(saved, secondPath, TestContext.Current.CancellationToken));

        Assert.Equal(expected, await Bytes(firstPath));
        Assert.Equal(expected, await Bytes(secondPath));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(expected)), opened.Revision.ContentHash);
        Assert.Equal(first.Revision, opened.Revision);
        Assert.Equal(first.Revision, copy.Revision);
        Assert.Equal("demo-rule", copy.Document.RuleId);
        Assert.False(copy.IsDirty);
        Assert.DoesNotContain((byte)'\r', expected);
        Assert.Equal((byte)'\n', expected[^1]);
        Assert.NotEqual((byte)'\n', expected[^2]);
        Assert.Equal(Encoding.UTF8.GetBytes(copy.Document.CanonicalText), expected);
    }

    /// <summary>Undo restores canonical content even if whitespace and comments differ from disk.</summary>
    [Fact]
    public async Task DirtyStateClearsAfterUndoToCanonicalContent()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession edited = Success(service.Edit(opened, EditedText));

        SavedRuleFileSession undone = Success(service.Edit(edited, "# comment\n" + Text.Replace("\n", "\r\n", StringComparison.Ordinal)));

        Assert.True(edited.IsDirty);
        Assert.False(undone.IsDirty);
        Assert.Equal(opened.Revision, undone.Revision);
        Assert.Equal(opened.Document, undone.Document);
        Assert.Equal(SavedRuleFileStatus.Success, service.Close(undone).Status);
    }

    /// <summary>Save refuses an identity edit, including when changing only the target filename.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveCannotSilentlyRenameTheLogicalRule(bool saveAs)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession edited = Success(service.Edit(opened, Text.Replace("demo-rule", "new-id", StringComparison.Ordinal)));

        SavedRuleFileResult result = saveAs
            ? await service.SaveAsAsync(edited, workspace.PathFor("new.yaml"), TestContext.Current.CancellationToken)
            : await service.SaveAsync(edited, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.RuleIdChanged, result.Status);
        Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(path));
        Assert.False(File.Exists(workspace.PathFor("new.yaml")));
    }

    /// <summary>Validation carries located canonical reader diagnostics and no partial document.</summary>
    [Fact]
    public void InvalidTextReturnsLocatedDiagnostics()
    {
        SavedRuleFileCodec codec = new();

        SavedRuleFileValidation result = codec.Read(Text + "unexpected: true\n");

        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.Status);
        Assert.Null(result.Document);
        SavedRuleFileDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("UnknownField", diagnostic.Code);
        Assert.Equal("$.unexpected", diagnostic.Subject);
        Assert.Equal(9, diagnostic.Line);
        Assert.Equal(1, diagnostic.Column);
    }

    /// <summary>Reload requires explicit discard and then adopts the current disk snapshot.</summary>
    [Fact]
    public async Task ReloadAndCloseRespectDirtyContent()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession edited = Success(service.Edit(opened, EditedText));
        _ = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes("# externally saved\n" + Text));

        SavedRuleFileResult refused = await service.ReloadAsync(edited, TestContext.Current.CancellationToken);
        SavedRuleFileSession reloaded = Success(await service.ReloadAsync(edited, TestContext.Current.CancellationToken, discardChanges: true));

        Assert.Equal(SavedRuleFileStatus.DirtyCloseRefused, refused.Status);
        Assert.Equal(opened.Document, reloaded.Document);
        Assert.NotEqual(opened.Revision, reloaded.Revision);
        Assert.False(reloaded.IsDirty);
    }

    /// <summary>The file lifecycle preserves declared base references for the canonical history binder.</summary>
    [Fact]
    public async Task SaveAsPreservesIdentityHistoryReferencesWithoutInventingAliases()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        string text = Text + "base: \"historical-rule-id\"\n";
        SavedRuleFileSession created = Success(service.Create(text));

        SavedRuleFileSession saved = Success(await service.SaveAsAsync(created, workspace.PathFor("unrelated-name.yaml"), TestContext.Current.CancellationToken));

        Assert.Equal(created.Document, saved.Document);
        Assert.Equal("demo-rule", saved.OriginalRuleId);
        Assert.Contains("base: \"historical-rule-id\"\n", saved.Document.CanonicalText, StringComparison.Ordinal);
    }

    private static SavedRuleDocumentLifecycleUseCase Service(TempWorkspace workspace, SavedRuleFileStorageSeams? seams = null)
    {
        SavedRuleDocumentStorage storage = new([workspace.Root], [])
        {
            FileSeams = seams ?? new SavedRuleFileStorageSeams(AtomicFileWriteScope.Open),
        };
        return new SavedRuleDocumentLifecycleUseCase(storage, new SavedRuleFileCodec());
    }

    private static SavedRuleFileSession Success(SavedRuleFileResult result)
    {
        Assert.Equal(SavedRuleFileStatus.Success, result.Status);
        return Assert.IsType<SavedRuleFileSession>(result.Session);
    }

    private static async Task<byte[]> Bytes(string path)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using MemoryStream snapshot = new();
        await stream.CopyToAsync(snapshot, TestContext.Current.CancellationToken);
        return snapshot.ToArray();
    }
}
