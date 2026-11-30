using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

public sealed partial class SavedRuleFileServiceTests
{
    /// <summary>Catalog files remain readable but cannot be replaced even with an explicit revision choice.</summary>
    [Fact]
    public async Task CatalogAuthorityCannotBeOverriddenByARevisionChoice()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string authoring = workspace.PathFor("authoring");
        string catalog = workspace.PathFor("catalog");
        _ = Directory.CreateDirectory(authoring);
        _ = Directory.CreateDirectory(catalog);
        string path = workspace.Write("catalog/rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentStorage storage = new([authoring], [catalog]);
        SavedRuleDocumentLifecycleUseCase service = new(storage, new SavedRuleFileCodec());
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));

        SavedRuleFileResult result = await service.SaveAsync(Success(service.Edit(opened, EditedText)), TestContext.Current.CancellationToken, opened.Revision);

        Assert.Equal(SavedRuleFileStatus.AccessDenied, result.Status);
        Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(path));
    }

    /// <summary>The configured authoring root cannot be escaped by an absolute or parent path.</summary>
    [Fact]
    public async Task OutsideRootsCannotBeReadOrWritten()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string root = workspace.PathFor("authoring");
        _ = Directory.CreateDirectory(root);
        string path = workspace.Write("outside.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentStorage storage = new([root], []);
        SavedRuleDocumentLifecycleUseCase service = new(storage, new SavedRuleFileCodec());

        SavedRuleFileResult opened = await service.OpenAsync(path, TestContext.Current.CancellationToken);
        SavedRuleFileResult written = await service.SaveAsAsync(Success(service.Create(EditedText)), path, TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.AccessDenied, opened.Status);
        Assert.Equal(SavedRuleFileStatus.AccessDenied, written.Status);
        Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(path));
    }

    /// <summary>A direct storage caller cannot bypass canonical encoding or final-LF requirements.</summary>
    [Theory]
    [InlineData("missing-final-lf")]
    [InlineData("windows\r\n")]
    [InlineData("\uFEFFbom\n")]
    [InlineData("")]
    public async Task StorageRefusesNonCanonicalEncoding(string text)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentStorage storage = new([workspace.Root], []);

        SavedRuleFileReadResult result = await storage.CompareExchangeAsync(workspace.PathFor("new.yaml"), text,
            new SavedRuleFileRevision(null), TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.InvalidEncoding, result.Status);
        Assert.Empty(Directory.GetFiles(workspace.Root));
    }

    /// <summary>An oversized canonical document is refused before staging or publication.</summary>
    [Fact]
    public async Task OversizedWriteDoesNotCreateAnyFile()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentStorage storage = new([workspace.Root], []);

        SavedRuleFileReadResult result = await storage.CompareExchangeAsync(workspace.PathFor("new.yaml"),
            new string('x', SavedRuleDocumentStorage.MaximumRuleFileBytes) + "\n",
            new SavedRuleFileRevision(null), TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.TooLarge, result.Status);
        Assert.Empty(Directory.GetFiles(workspace.Root));
    }

    /// <summary>Every save revalidates the canonical snapshot instead of trusting caller-created records.</summary>
    [Fact]
    public async Task InvalidEditedSnapshotCannotReachStorage()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession session = Success(service.Create(Text)) with
        {
            Document = new SavedRuleFileDocument("demo-rule", "invalid"),
        };

        SavedRuleFileResult result = await service.SaveAsAsync(session, workspace.PathFor("new.yaml"), TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.Status);
        Assert.Empty(Directory.GetFiles(workspace.Root));
    }

    /// <summary>The legacy constructor cannot accidentally serve the staged v1 format.</summary>
    [Fact]
    public void LegacyConstructorReturnsUnavailableForV1()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentStorage storage = new([workspace.Root], []);
        SavedRuleDocumentLifecycleUseCase service = new(storage, new SavedRuleDocumentIdentityReader());

        SavedRuleFileResult result = service.Create(Text);

        Assert.Equal(SavedRuleFileStatus.Unavailable, result.Status);
        Assert.Null(result.Session);
    }

    /// <summary>Raw-byte conflict comparison still works when another program wrote invalid UTF-8.</summary>
    [Fact]
    public async Task InvalidUtf8ExternalRevisionStillRequiresExplicitChoice()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession session = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        _ = workspace.Write("rule.yaml", [0xFF]);

        SavedRuleFileResult conflict = await service.SaveAsync(session, TestContext.Current.CancellationToken);
        byte[] beforeChoice = await Bytes(path);
        SavedRuleFileSession replaced = Success(await service.SaveAsync(session, TestContext.Current.CancellationToken, conflict.ObservedRevision));

        Assert.Equal(SavedRuleFileStatus.ChangedOnDisk, conflict.Status);
        byte[] external = [0xFF];
        Assert.Equal(external, beforeChoice);
        Assert.Equal(session.Document, replaced.Document);
    }

    /// <summary>The existing reader rejects escaped final LF in a restricted pattern field through the file route.</summary>
    [Fact]
    public void PatternFieldCannotHideEscapedFinalLf()
    {
        SavedRuleFileCodec codec = new();
        string text = Text.Replace("steps: []", "steps:\n  -\n    kind: \"script\"\n    name: \"adjust-header\\n\"\n    parameters: []", StringComparison.Ordinal);

        SavedRuleFileValidation result = codec.Read(text);

        Assert.Equal(SavedRuleFileStatus.InvalidDocument, result.Status);
        Assert.Equal("InvalidField", Assert.Single(result.Diagnostics).Code);
    }
}
