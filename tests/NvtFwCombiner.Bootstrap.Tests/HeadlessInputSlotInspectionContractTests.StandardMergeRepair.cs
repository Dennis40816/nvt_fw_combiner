// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class HeadlessInputSlotInspectionContractTests
{
    /// <summary>A captured content error keeps the exact picker available while execution remains blocked.</summary>
    [Fact]
    public void Nt51950ContentErrorRetainsExactPickerForTpRepair()
    {
        ReloadCatalog();
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);
        byte[] dp = new byte[0x40000];
        byte[] tp = new byte[0x3C000];
        CompiledAuthoringSessionPreparation prepared = _host.Services.StandardMergeAuthoring.PrepareSession(
            session, "NT51950",
            [
                new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.DpInput, "dp.bin", dp),
                new CompiledAuthoringSelectedInput(CompositionAddressSpaceIds.TpInput, "tp.bin", tp),
            ]);
        ActiveSessionSnapshot snapshot = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        AuthoringInputSlotStatus error = Assert.Single(snapshot.InputSlotStatuses,
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.TpInput);
        Assert.Equal(AuthoringSlotLifecycle.Error, error.InspectionLifecycle);
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountUnreadable, error.InspectionIssueCode);
        Assert.True(error.BlocksBuild);
        Assert.Equal(FileStamp.FromBytes(tp), error.FileStamp);
        Assert.True(error.AcceptedBytes is null);
        Assert.False(snapshot.HasCurrentInputInspection);

        CompiledAuthoringSelectionSnapshot retained = _host.Services.StandardMergeAuthoring.GetAuthoringSnapshot(
            "NT51950", [CompositionAddressSpaceIds.DpInput, CompositionAddressSpaceIds.TpInput],
            new Dictionary<string, FileStamp>
            {
                [CompositionAddressSpaceIds.DpInput] = FileStamp.FromBytes(dp),
                [CompositionAddressSpaceIds.TpInput] = FileStamp.FromBytes(tp),
            }, snapshot.AuthoringRevision, snapshot);

        Assert.Same(snapshot.ExactCapability, Assert.Single(retained.Catalog.Routes).ExactCapability);
        Assert.True(Assert.Single(retained.Slots,
            static slot => slot.SlotId == CompositionAddressSpaceIds.TpInput).CanSelect);
        Assert.True(session.Activate(retained).Succeeded);
        Assert.False(session.CurrentSnapshot!.HasCurrentInputInspection);
        Assert.True(Assert.Single(session.CurrentSnapshot.InputSlotStatuses,
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.TpInput).BlocksBuild);
    }
}
