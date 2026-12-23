using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class FirmwareInspectionSnapshotTests
{
    /// <summary>
    /// N-140: a null classification makes Infrastructure read DP metadata while the UI hides it. On the
    /// full-image path the two cannot diverge, because every declared view capacity stays classified, also
    /// with any one 4 KiB block erased.
    /// </summary>
    [Fact]
    public void EveryFullImageViewCapacityStaysClassifiedWithAnyOneBlockErased()
    {
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        var resolver = new FirmwareArtifactClassificationResolver(host.Catalog, host.Compiler);
        IReadOnlyList<ResolvedMetadataPlan> views = host.Catalog.GetCurrentSnapshot().FullImageMetadataPlans;
        Assert.NotEmpty(views);
        foreach (ResolvedMetadataPlan view in views)
        {
            CanonicalFullImageMetadataContext context = view.Definition.FullImageContext!;
            byte[] image = CreateNonUniformArtifact(checked((int)context.View.ImageMap.CapacityBytes));
            Assert.NotNull(resolver.Resolve(context.MemberId, null, image));
            for (int start = 0; start < image.Length; start += 0x1000)
            {
                byte[] erased = (byte[])image.Clone();
                Array.Fill(erased, (byte)0xFF, start, 0x1000);
                Assert.NotNull(resolver.Resolve(context.MemberId, null, erased));
            }
        }
    }

    /// <summary>
    /// N-140: a file on disk that no Standard layout matches is unclassified, and no DP metadata is read
    /// for it either, so both null checks end in the same visible result.
    /// </summary>
    [Fact]
    public async Task UnclassifiedFileCarriesNoDpMetadataThroughTheInspectionExperienceAsync()
    {
        string path = Path.Combine(
            Directory.CreateDirectory(IsolatedLocalState.CreateDirectory()).FullName, "unmatched.bin");
        await File.WriteAllBytesAsync(
            path, CreateNonUniformArtifact(0x50000), TestContext.Current.CancellationToken);

        FirmwareInspectionBatchResult batch =
            await BootstrapTestHost.Services.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                "NT51929",
                [new FirmwareInspectionSnapshotInput("base", path)],
                TestContext.Current.CancellationToken);

        FirmwareInspectionSnapshot snapshot = batch.InspectionsById["base"];
        Assert.Null(snapshot.ArtifactClassification);
        Assert.Null(snapshot.DpVersion);
        Assert.Null(snapshot.CmiDpCode);
        Assert.Null(snapshot.DpMetadataPrerequisite);
    }
}
