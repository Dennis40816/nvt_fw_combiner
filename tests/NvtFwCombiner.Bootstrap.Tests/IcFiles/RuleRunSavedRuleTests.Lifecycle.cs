// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class RuleRunSavedRuleTests
{
    /// <summary>A created and edited rule survives both save paths and runs from its reopened file.</summary>
    [Fact]
    public async Task CreatedEditedSavedAndReopenedRuleRunsCompleteOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        _ = workspace.Write("input.bin", [0xA5]);
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        SavedRuleDocumentLifecycleUseCase files = new(
            new SavedRuleDocumentStorage([workspace.Root], []), new SavedRuleFileCodec());
        SavedRuleFileSession created = FileSession(files.Create(Document("flash")));
        SavedRuleFileSession edited = FileSession(files.Edit(created,
            created.Document.CanonicalText.Replace("0x22", "0x33", StringComparison.Ordinal)));
        string path = workspace.PathFor("user.yaml");
        SavedRuleFileSession savedAs = FileSession(await files.SaveAsAsync(edited, path, TestContext.Current.CancellationToken));
        SavedRuleFileSession saved = FileSession(await files.SaveAsync(savedAs, TestContext.Current.CancellationToken));
        Assert.Equal(SavedRuleFileStatus.Success, files.Close(saved).Status);
        SavedRuleDocumentLifecycleUseCase reader = new(
            new SavedRuleDocumentStorage([workspace.Root], []), new SavedRuleFileCodec());
        SavedRuleFileSession opened = FileSession(await reader.OpenAsync(path, TestContext.Current.CancellationToken));
        Assert.True(created.IsDirty);
        Assert.True(edited.IsDirty);
        Assert.False(saved.IsDirty);
        Assert.False(opened.IsDirty);
        Assert.Equal(edited.Document, opened.Document);
        Assert.Equal(saved.Revision, opened.Revision);
        Assert.Equal(path, opened.DocumentReference);
        using RuleRunService service = new(Stages(Adapter(Catalog(), workspace), workspace), new ManualTimeProvider());

        RuleRunResult.Completed result = Assert.IsType<RuleRunResult.Completed>(await service.RunAsync(new RuleRunRequest(
            new RuleReference.SavedFile(opened.DocumentReference!), [], [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")), "user.bin"), TestContext.Current.CancellationToken));

        using FileStream output = File.OpenRead(result.Receipt.OutputId);
        using MemoryStream bytes = new();
        await output.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        Assert.Equal([0x33, .. new byte[31]], bytes.ToArray());
        Assert.Equal("user-overlap", result.Report.RuleId);
        Assert.DoesNotContain(result.Report.Checks, static issue => issue.Severity == CompositionIssueSeverity.Error);
    }

    /// <summary>The General parent still stops at its existing unsupported lowering boundary without publishing.</summary>
    [Fact]
    public async Task SavedGeneralRuleStopsAtUnsupportedCompilation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        _ = workspace.Write("input.bin", [0xA5]);
        _ = Directory.CreateDirectory(workspace.PathFor("output"));
        SavedRuleDocumentLifecycleUseCase files = new(
            new SavedRuleDocumentStorage([workspace.Root], []), new SavedRuleFileCodec());
        SavedRuleFileSession created = FileSession(files.Create(FillDocument(null)));
        SavedRuleFileSession edited = FileSession(files.Edit(created, FillDocument(165)));
        string path = workspace.PathFor("user.yaml");
        _ = FileSession(await files.SaveAsAsync(edited, path, TestContext.Current.CancellationToken));
        SavedRuleFileSession opened = FileSession(await files.OpenAsync(path, TestContext.Current.CancellationToken));
        using RuleRunService service = new(Stages(Adapter(FillCatalog(), workspace), workspace), new ManualTimeProvider());

        RuleRunResult.Blocked result = Assert.IsType<RuleRunResult.Blocked>(await service.RunAsync(new RuleRunRequest(
            new RuleReference.SavedFile(opened.DocumentReference!), [], [],
            new RuleOutputTarget.Directory(workspace.PathFor("output")), "user.bin"), TestContext.Current.CancellationToken));

        Assert.Equal("rule.compile.UnsupportedPlan", result.Code);
        Assert.Equal("merge", result.Subject);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.PathFor("output")));
    }

    private static SavedRuleFileSession FileSession(SavedRuleFileResult result)
    {
        Assert.Equal(SavedRuleFileStatus.Success, result.Status);
        return Assert.IsType<SavedRuleFileSession>(result.Session);
    }
}
