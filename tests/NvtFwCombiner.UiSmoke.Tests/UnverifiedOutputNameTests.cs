// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The output confirmation keeps the marked name of an unverified candidate and says why.</summary>
public sealed class UnverifiedOutputNameTests
{
    /// <summary>A replaced name is refused in three lines and restored, with or without a bundle folder.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task UnverifiedCandidateOutputNameCannotBeReplaced(bool chinese, bool bundle)
    {
        using var workspace = TempWorkspace.Create("unverified-output-name");
        using var destination = TempWorkspace.Create("unverified-output-destination");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        _ = await StandardMergeMinimumCommonFwTests.LoadNt51925Async(host, workspace, [1, 0, 0]);
        // This DP slot accepts a file only after the TP file, so the shared helper's DP selection is ignored. Select it now.
        using (var golden = StandardMergeGoldenManifest.Load())
        {
            string dp = golden.ManifestPath(golden.CaseByIc("51926", "nt51926-gen-flash").GetProperty("inputs")
                .GetProperty("dp-input"));
            await host.Shell.WorkflowSession.SetSlotFileAsync(Domain.Composition.CompositionSlotIds.MergeDp,
                workspace.Write("dp-selected.bin", File.ReadAllBytes(dp)), TestContext.Current.CancellationToken);
        }
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputDeliveryConfirmationViewModel confirmation = host.Shell.OutputDelivery;
        confirmation.SetParentDirectory(destination.Root);
        confirmation.SetBundleEnabled(bundle);
        string marked = confirmation.OutputFileName;
        Assert.EndsWith("_UNVERIFIED.bin", marked, StringComparison.Ordinal);
        Assert.True(confirmation.CanConfirm, confirmation.ValidationMessage);
        string refusal = confirmation.Text.Get("OutputDeliveryNameFixed");
        Assert.Equal(3, refusal.Split('\n').Length);

        if (!bundle)
        {
            // Without a bundle folder the name can also be replaced in the save dialog.
            Assert.NotEqual(refusal, confirmation.ValidationMessage);
            Assert.False(confirmation.RefusesPickedName(Path.Combine(destination.Root, confirmation.DeliveryOutputFileName)));
            string renamed = Path.Combine(destination.Root, "renamed.bin");
            await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(confirmation,
                () => Task.FromResult<string?>(renamed), static () => Task.FromResult<string?>(null));

            Assert.True(confirmation.IsOpen);
            Assert.Equal(refusal, confirmation.ValidationMessage);
            Assert.False(File.Exists(renamed));
        }

        confirmation.BeginOutputFileNameEdit();
        confirmation.SetOutputFileName(marked.Replace("_UNVERIFIED", string.Empty, StringComparison.Ordinal));

        Assert.False(confirmation.CanConfirm);
        Assert.Equal(refusal, confirmation.ValidationMessage);

        confirmation.CompleteOutputFileNameEdit();

        Assert.Equal(marked, confirmation.OutputFileName);
        Assert.Equal(refusal, confirmation.ValidationMessage);
        Assert.True(confirmation.CanConfirm, confirmation.ValidationMessage);
    }
}
