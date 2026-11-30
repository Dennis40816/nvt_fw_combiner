using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

public sealed partial class SavedRuleFileServiceTests
{
    /// <summary>Changed bytes require an explicit revision choice; a later change invalidates that choice.</summary>
    [Fact]
    public async Task ExternalChangesRequireCurrentExplicitChoice()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession edited = Success(service.Edit(opened, EditedText));
        _ = workspace.Write("rule.yaml", [1, 2, 3]);

        SavedRuleFileResult conflict = await service.SaveAsync(edited, TestContext.Current.CancellationToken);
        _ = workspace.Write("rule.yaml", [4, 5, 6]);
        SavedRuleFileResult staleChoice = await service.SaveAsync(edited, TestContext.Current.CancellationToken, conflict.ObservedRevision);
        SavedRuleFileSession saved = Success(await service.SaveAsync(edited, TestContext.Current.CancellationToken, staleChoice.ObservedRevision));

        Assert.Equal(SavedRuleFileStatus.ChangedOnDisk, conflict.Status);
        Assert.Equal(SavedRuleFileStatus.ChangedOnDisk, staleChoice.Status);
        Assert.NotEqual(conflict.ObservedRevision, staleChoice.ObservedRevision);
        Assert.Equal(edited.Document, saved.Document);
        Assert.Equal(Encoding.UTF8.GetBytes(saved.Document.CanonicalText), await Bytes(path));
    }

    /// <summary>Deletion cannot silently recreate an opened document.</summary>
    [Fact]
    public async Task DeletedFileRequiresExplicitRecreation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));
        File.Delete(path);

        SavedRuleFileResult refused = await service.SaveAsync(opened, TestContext.Current.CancellationToken);
        bool existedBeforeChoice = File.Exists(path);
        SavedRuleFileSession recreated = Success(await service.SaveAsync(opened, TestContext.Current.CancellationToken, refused.ObservedRevision));

        Assert.Equal(SavedRuleFileStatus.DeletedOnDisk, refused.Status);
        Assert.Equal(new SavedRuleFileRevision(null), refused.ObservedRevision);
        Assert.False(existedBeforeChoice);
        Assert.Equal(opened.Document, recreated.Document);
    }

    /// <summary>Save As refuses an existing destination and only replaces the explicitly observed revision.</summary>
    [Fact]
    public async Task SaveAsRequiresExplicitChoiceForExistingTarget()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] original = [7, 8, 9];
        string path = workspace.Write("existing.yaml", original);
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession created = Success(service.Create(Text));

        SavedRuleFileResult refused = await service.SaveAsAsync(created, path, TestContext.Current.CancellationToken);
        byte[] preserved = await Bytes(path);
        SavedRuleFileSession saved = Success(await service.SaveAsAsync(created, path, TestContext.Current.CancellationToken, refused.ObservedRevision));

        Assert.Equal(SavedRuleFileStatus.AlreadyExists, refused.Status);
        Assert.Equal(original, preserved);
        Assert.Equal("demo-rule", saved.Document.RuleId);
    }

    /// <summary>Two independently created services cannot both publish edits against the same stale revision.</summary>
    [Fact]
    public async Task ConcurrentServicesHaveOneWinner()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        TaskCompletionSource staged = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource allowCommit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SavedRuleDocumentLifecycleUseCase first = Service(workspace, Interpose(async token =>
        {
            _ = staged.TrySetResult();
            await allowCommit.Task.WaitAsync(token);
        }));
        SavedRuleDocumentLifecycleUseCase second = Service(workspace);
        SavedRuleFileSession openedFirst = Success(await first.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession openedSecond = Success(await second.OpenAsync(path, TestContext.Current.CancellationToken));
        SavedRuleFileSession editFirst = Success(first.Edit(openedFirst, EditedText));
        SavedRuleFileSession editSecond = Success(second.Edit(openedSecond, Text.Replace("flash", "other-layout", StringComparison.Ordinal)));

        Task<SavedRuleFileResult> firstSave = first.SaveAsync(editFirst, TestContext.Current.CancellationToken).AsTask();
        await staged.Task.WaitAsync(TestContext.Current.CancellationToken);
        Task<SavedRuleFileResult> secondSave = second.SaveAsync(editSecond, TestContext.Current.CancellationToken).AsTask();
        _ = allowCommit.TrySetResult();
        SavedRuleFileResult[] results = await Task.WhenAll(firstSave, secondSave);

        Assert.Equal(SavedRuleFileStatus.Success, results[0].Status);
        Assert.Equal(SavedRuleFileStatus.ChangedOnDisk, results[1].Status);
        SavedRuleFileResult winner = Assert.Single(results, static result => result.Status == SavedRuleFileStatus.Success);
        _ = Assert.Single(results, static result => result.Status == SavedRuleFileStatus.ChangedOnDisk);
        Assert.Equal(Encoding.UTF8.GetBytes(Success(winner).Document.CanonicalText), await Bytes(path));
    }

    /// <summary>A change after staging is detected again immediately before replace.</summary>
    [Fact]
    public async Task ChangeDuringStagingPreservesExternalBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        SavedRuleFileStorageSeams seams = Interpose(token =>
        {
            token.ThrowIfCancellationRequested();
            _ = workspace.Write("rule.yaml", [4, 3, 2, 1]);
            return ValueTask.CompletedTask;
        });
        SavedRuleDocumentLifecycleUseCase service = Service(workspace, seams);
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));

        SavedRuleFileResult result = await service.SaveAsync(Success(service.Edit(opened, EditedText)), TestContext.Current.CancellationToken);

        Assert.Equal(SavedRuleFileStatus.ChangedOnDisk, result.Status);
        byte[] expected = [4, 3, 2, 1];
        Assert.Equal(expected, await Bytes(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(workspace.Root)));
    }

    /// <summary>Cancellation after staging but before replace preserves the complete old file.</summary>
    [Fact]
    public async Task CancellationAtReplaceBoundaryPreservesOldFileAndCleansStaging()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.Write("rule.yaml", Encoding.UTF8.GetBytes(Text));
        using CancellationTokenSource cancellation = new();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace, Interpose(_ =>
        {
            cancellation.Cancel();
            return ValueTask.CompletedTask;
        }));
        SavedRuleFileSession opened = Success(await service.OpenAsync(path, TestContext.Current.CancellationToken));

        SavedRuleFileResult result = await service.SaveAsync(Success(service.Edit(opened, EditedText)), cancellation.Token);

        Assert.Equal(SavedRuleFileStatus.Canceled, result.Status);
        Assert.Equal(Encoding.UTF8.GetBytes(Text), await Bytes(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(workspace.Root)));
    }

    /// <summary>A canceled request never creates a destination or leaks a staging file.</summary>
    [Fact]
    public async Task PreCanceledOperationsReturnTypedCancellation()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        SavedRuleDocumentLifecycleUseCase service = Service(workspace);
        SavedRuleFileSession created = Success(service.Create(Text));
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        SavedRuleFileResult saved = await service.SaveAsAsync(created, workspace.PathFor("new.yaml"), cancellation.Token);
        SavedRuleFileResult opened = await service.OpenAsync(workspace.PathFor("new.yaml"), cancellation.Token);

        Assert.Equal(SavedRuleFileStatus.Canceled, saved.Status);
        Assert.Equal(SavedRuleFileStatus.Canceled, opened.Status);
        Assert.Empty(Directory.GetFiles(workspace.Root));
    }

    private static SavedRuleFileStorageSeams Interpose(Func<CancellationToken, ValueTask> beforeReplace)
    {
        return new SavedRuleFileStorageSeams(path => new InterposedScope(AtomicFileWriteScope.Open(path), beforeReplace));
    }

    private sealed class InterposedScope(IAtomicFileWriteScope inner, Func<CancellationToken, ValueTask> action) : IAtomicFileWriteScope
    {
        public ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            return inner.WriteAsync(bytes, cancellationToken);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, LocalFileWriteMode mode, CancellationToken cancellationToken)
        {
            return inner.WriteAsync(bytes, mode, cancellationToken);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, LocalFileWriteMode mode,
            Func<CancellationToken, ValueTask> beforeReplace, CancellationToken cancellationToken)
        {
            return inner.WriteAsync(bytes, mode, async token =>
            {
                await action(token);
                await beforeReplace(token);
            }, cancellationToken);
        }

        public void Dispose()
        {
            inner.Dispose();
        }
    }
}
