using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeWorkflowTests
{
    /// <summary>AB primary, A-only delivery, Dummy intermediate and sources share one atomic bundle.</summary>
    [Fact]
    public async Task AbAdditionalDeliveryAndSourcesCommitInsideOneAtomicBundle()
    {
        const int dpLength = 0x80000;
        const int tpLength = 0x40000;
        using var inputs = TempWorkspace.Create("nvt-fw-combiner-ui-ab-bundle-inputs");
        using var destination = TempWorkspace.Create("nvt-fw-combiner-ui-ab-bundle-output");
        byte[] dp = new byte[dpLength];
        WriteUiAbCmi(dp, 0, major: 0x06, minor: 0x05, jira: 0x123);
        WriteUiAbCmi(dp, tpLength, major: 0x07, minor: 0x08, jira: 0x456);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            inputs.Write("dp-ab.bin", dp),
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpAInput,
            inputs.Write("tp-a.bin", CreateUiAbTpImage(0x81, 0x00, 1, 4, 1, 0x5102)),
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpBInput,
            inputs.Write("tp-b.bin", CreateUiAbTpImage(0x82, 0x03, 2, 0, 0, 0x6A5C)),
            TestContext.Current.CancellationToken);
        Assert.True(viewModel.Merge.CanBuildMerge);

        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(viewModel.OutputDelivery.OffersAdditionalDelivery);
        viewModel.OutputDelivery.SetBundleEnabled(true);
        viewModel.OutputDelivery.SetAdditionalDeliveryEnabled(true);
        viewModel.OutputDelivery.SetParentDirectory(destination.Root);
        viewModel.OutputDelivery.SetBundleFolderName("ab-build");

        await viewModel.OutputDelivery.ConfirmBundleAsync();

        string bundle = Path.Combine(destination.Root, "ab-build");
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.True(Directory.Exists(bundle));
        Assert.Empty(Directory.EnumerateFiles(destination.Root, "*.bin"));
        Assert.Equal(6, Directory.EnumerateFiles(bundle, "*.bin").Count());
        using var report = JsonDocument.Parse(viewModel.Reports.LoadedReportJson);
        JsonElement[] artifacts =
        [
            .. report.RootElement.GetProperty("BundleDelivery")
                .GetProperty("Artifacts")
                .EnumerateArray(),
        ];
        JsonElement additional = Assert.Single(artifacts, static artifact =>
            artifact.GetProperty("Role").GetString() == "additional-delivery");
        Assert.Equal(
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            additional.GetProperty("BindingId").GetString());
        string additionalPath = Path.Combine(
            bundle,
            additional.GetProperty("DeliveredFileName").GetString()!);
        Assert.True(File.Exists(additionalPath));
        JsonElement primary = Assert.Single(artifacts, static artifact =>
            artifact.GetProperty("Role").GetString() == "output");
        string primaryPath = Path.Combine(bundle, primary.GetProperty("DeliveredFileName").GetString()!);
        JsonElement intermediate = Assert.Single(artifacts, static artifact =>
            artifact.GetProperty("Role").GetString() == "intermediate");
        Assert.Equal("ab-dummy-dp", intermediate.GetProperty("BindingId").GetString());
        string intermediatePath = Path.Combine(bundle, intermediate.GetProperty("DeliveredFileName").GetString()!);
        Assert.True(File.Exists(intermediatePath));
        Assert.False(StringComparer.OrdinalIgnoreCase.Equals(primaryPath, intermediatePath));
        Assert.False(StringComparer.OrdinalIgnoreCase.Equals(additionalPath, intermediatePath));
        byte[] intermediateBytes = await File.ReadAllBytesAsync(
            intermediatePath,
            TestContext.Current.CancellationToken);
        Assert.Equal(intermediateBytes.LongLength, intermediate.GetProperty("Size").GetInt64());
        Assert.Equal(
            Convert.ToHexStringLower(SHA256.HashData(intermediateBytes)),
            intermediate.GetProperty("Sha256").GetString());
        byte[] primaryBytes = await File.ReadAllBytesAsync(
            primaryPath,
            TestContext.Current.CancellationToken);
        byte[] additionalBytes = await File.ReadAllBytesAsync(
            additionalPath,
            TestContext.Current.CancellationToken);
        JsonElement delivery = Assert.Single(
            report.RootElement.GetProperty("DeliveryArtifacts").EnumerateArray());
        Assert.Equal(0, delivery.GetProperty("SourceRange").GetProperty("Start").GetInt64());
        Assert.Equal(additionalBytes.LongLength, delivery.GetProperty("SourceRange").GetProperty("Length").GetInt64());
        Assert.True(primaryBytes.AsSpan(0, additionalBytes.Length).SequenceEqual(additionalBytes));
        Assert.Equal(
            Convert.ToHexStringLower(SHA256.HashData(additionalBytes)),
            delivery.GetProperty("Sha256").GetString());

        await viewModel.Merge.ToggleAbDummyDpCommand.ExecuteAsync(null);
        await viewModel.Merge.ConfirmAbDummyDpCommand.ExecuteAsync(null);
        Assert.True(viewModel.Merge.UseDummyDpForAbMerge);
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        viewModel.OutputDelivery.SetBundleEnabled(true);
        viewModel.OutputDelivery.SetAdditionalDeliveryEnabled(false);
        viewModel.OutputDelivery.SetParentDirectory(destination.Root);
        viewModel.OutputDelivery.SetBundleFolderName("explicit-dummy");
        string dummyFileName = viewModel.OutputDelivery.OutputFileName;
        await viewModel.OutputDelivery.ConfirmBundleAsync();
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        byte[] dummyBytes = await File.ReadAllBytesAsync(
            Path.Combine(destination.Root, "explicit-dummy", dummyFileName),
            TestContext.Current.CancellationToken);
        Assert.Equal(dummyBytes, intermediateBytes);
    }

    /// <summary>Cancelling the loose A-only picker after choosing a primary publishes nothing.</summary>
    [Fact]
    public async Task AbLooseAdditionalPickerCancellationDoesNotRunOrPublishPrimary()
    {
        const int dpLength = 0x80000;
        const int tpLength = 0x40000;
        using var inputs = TempWorkspace.Create("nvt-fw-combiner-ui-ab-cancel-inputs");
        using var destination = TempWorkspace.Create("nvt-fw-combiner-ui-ab-cancel-output");
        byte[] dp = new byte[dpLength];
        WriteUiAbCmi(dp, 0, major: 0x06, minor: 0x05, jira: 0x123);
        WriteUiAbCmi(dp, tpLength, major: 0x07, minor: 0x08, jira: 0x456);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51929";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.DpAbInput,
            inputs.Write("dp-ab.bin", dp),
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpAInput,
            inputs.Write("tp-a.bin", CreateUiAbTpImage(0x81, 0x00, 1, 4, 1, 0x5102)),
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionAddressSpaceIds.TpBInput,
            inputs.Write("tp-b.bin", CreateUiAbTpImage(0x82, 0x03, 2, 0, 0, 0x6A5C)),
            TestContext.Current.CancellationToken);
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        viewModel.OutputDelivery.SetBundleEnabled(false);
        viewModel.OutputDelivery.SetAdditionalDeliveryEnabled(true);
        UiRunResultViewModel before = viewModel.RunSession.LastRunResult;
        int primaryPickCount = 0;
        int additionalPickCount = 0;
        string primaryPath = Path.Combine(destination.Root, viewModel.OutputDelivery.OutputFileName);

        await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(
            viewModel.OutputDelivery,
            () =>
            {
                primaryPickCount++;
                return Task.FromResult<string?>(primaryPath);
            },
            () =>
            {
                additionalPickCount++;
                return Task.FromResult<string?>(null);
            });

        Assert.Equal(1, primaryPickCount);
        Assert.Equal(1, additionalPickCount);
        Assert.Same(before, viewModel.RunSession.LastRunResult);
        Assert.Empty(Directory.EnumerateFileSystemEntries(destination.Root));
    }

}
