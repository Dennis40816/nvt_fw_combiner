// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>Production session construction follows the current IC and mode's declared feature state.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProductionSessionUsesDeclaredFeatureState(bool enabled)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        IcBuiltInFirmwareSource source = enabled ? new(BuiltInIcTreeSource.Instance)
            : IcTreeResourceFixture.Changed("NT51929: true", "NT51929: false", "catalog/customizations.yaml");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: workspace.PathFor("state"), builtInFirmwareSource: source);
        CompositionHostServices authoring = await CompositionTestHost.CreateLoadedHostAsync();
        byte[] bytes = [1, 2, 3, 4];
        string path = workspace.Write("input.bin", bytes);
        GeneralMappingDraftState mappings = new([
            new GeneralMappingDraftRow("copy", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File(path),
                new ByteRange(0, 4), CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 4),
                OverlapPolicy.Reject, 1, "Copy the selected input.")]);
        GeneralAuthoringSessionPreparation prepared = await authoring.GeneralAuthoring.PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge), "NT51929",
            new GeneralMergeDraftState(new GeneralMergeOutputInitializer(16), mappings), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        IVendorOptionsSession options = host.CreateVendorOptionsSession(prepared.AcceptedSession!);
        Assert.Equal(enabled, options.Vendors.Count > 0);
        Assert.Null(options.SelectedVendor);
        Assert.Null(options.FooterIntent);
    }
}
