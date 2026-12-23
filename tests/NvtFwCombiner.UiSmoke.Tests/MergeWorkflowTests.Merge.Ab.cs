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
        using var inputs = TempWorkspace.Create("nvt-fw-combiner-ui-ab-bundle-inputs");
        using var destination = TempWorkspace.Create("nvt-fw-combiner-ui-ab-bundle-output");
        MainWindowViewModel viewModel = await CreateAbOutputNamingModelAsync(inputs);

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
        Assert.Equal(0x40000, delivery.GetProperty("SourceRange").GetProperty("Length").GetInt64());
        Assert.Equal(AFlashCodeByteOracle.Create(primaryBytes), additionalBytes);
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

    /// <summary>Each eligible IC offers A FlashCode unchecked. Cancelling the second picker publishes nothing.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public async Task AbLooseAdditionalPickerCancellationDoesNotRunOrPublishPrimary(string icId)
    {
        using var inputs = TempWorkspace.Create("nvt-fw-combiner-ui-ab-cancel-inputs");
        using var destination = TempWorkspace.Create("nvt-fw-combiner-ui-ab-cancel-output");
        MainWindowViewModel viewModel = await CreateAbOutputNamingModelAsync(inputs, icId);
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(viewModel.OutputDelivery.OffersAdditionalDelivery);
        Assert.False(viewModel.OutputDelivery.AdditionalDeliveryEnabled);
        Assert.Equal("256 KiB (262,144 bytes)", viewModel.OutputDelivery.AdditionalOutputSize);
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
