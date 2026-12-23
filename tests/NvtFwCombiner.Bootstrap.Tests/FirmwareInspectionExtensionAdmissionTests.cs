using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Fixed authoring routes share typed compiled extension admission.</summary>
public sealed class FirmwareInspectionExtensionAdmissionTests
{
    /// <summary>Standard Merge retains a rejected DP selection as terminal typed Error.</summary>
    [Fact]
    public void StandardMergeRejectsUnacceptedExtensionThroughSharedInspector()
    {
        IReadOnlyList<FirmwareInspectionSnapshotResult> results =
            BuiltInFirmwareInspection.InspectFirmwareBatch(
                BootstrapTestHost.Canonical,
                "NT51926", FirmwareInspectionWorkflow.StandardMerge,
                [
                    new FirmwareInspectionSnapshotInput(
                        "dp",
                        "standard-dp.txt",
                        AddressSpaceId: CompositionAddressSpaceIds.DpInput),
                    new FirmwareInspectionSnapshotInput(
                        "tp",
                        "standard-tp.bin",
                        AddressSpaceId: CompositionAddressSpaceIds.TpInput),
                ],
                path => new byte[path == "standard-dp.txt" ? 0x40000 : 0x35000]);

        AssertExtensionError(results, "dp", "standard-dp.txt");
    }

    /// <summary>AB Merge rejects one invalid logical input without workflow-specific validation.</summary>
    [Fact]
    public async Task AbMergeRejectsUnacceptedExtensionThroughSharedInspector()
    {
        using var workspace = TempWorkspace.Create("ab-extension-inspection");
        string dpPath = workspace.Write("ab-dp.bin", new byte[0x80000]);
        string tpAPath = workspace.Write("ab-tp-a.txt", CreateSingleIcTp());
        string tpBPath = workspace.Write("ab-tp-b.bin", CreateSingleIcTp());
        FirmwareInspectionBatchResult result =
            await BootstrapTestHost.Services.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
                "NT51929", FirmwareInspectionWorkflow.AbMerge,
                [
                    new FirmwareInspectionSnapshotInput(
                        CompositionAddressSpaceIds.DpAbInput,
                        dpPath,
                        AddressSpaceId: CompositionAddressSpaceIds.DpAbInput),
                    new FirmwareInspectionSnapshotInput(
                        CompositionAddressSpaceIds.TpAInput,
                        tpAPath,
                        AddressSpaceId: CompositionAddressSpaceIds.TpAInput),
                    new FirmwareInspectionSnapshotInput(
                        CompositionAddressSpaceIds.TpBInput,
                        tpBPath,
                        AddressSpaceId: CompositionAddressSpaceIds.TpBInput),
                ],
                TestContext.Current.CancellationToken);

        AssertExtensionError(
            [.. result.InspectionsById.Select(static pair => new FirmwareInspectionSnapshotResult(pair.Key, pair.Value))],
            CompositionAddressSpaceIds.TpAInput,
            tpAPath);
    }

    /// <summary>CtrlRAM Replace applies the same admission after exact base discovery.</summary>
    [Fact]
    public void CtrlRamReplaceRejectsUnacceptedExtensionThroughSharedInspector()
    {
        JsonElement fixtureCase = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace",
            "nt51950-fw200-single-auto-prj-676-20260717");
        JsonElement baseArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("artifactId").GetString() == "tp-input");
        JsonElement replacementArtifact = fixtureCase.GetProperty("artifacts").EnumerateArray().Single(
            artifact => artifact.GetProperty("originalFileName").GetString() == "NF_Ctrlram.bin");
        byte[] baseBytes = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(baseArtifact));
        byte[] replacementBytes = File.ReadAllBytes(
            CanonicalGoldenTestData.ArtifactPath(replacementArtifact));
        const string basePath = "ctrlram-base.bin";
        const string replacementPath = "nf-ctrlram.txt";
        ReplaceInputSlot replacementSlot = BootstrapTestHost.Services.CtrlRamAuthoring
            .GetDiscoveryDisplay("NT51950", IcNumberSelectionTokens.SingleChip)
            .InputSlots.Single(static slot => slot.SlotId == "replace-ctrlram-nf");

        IReadOnlyList<FirmwareInspectionSnapshotResult> results =
            BuiltInFirmwareInspection.InspectFirmwareBatch(
                BootstrapTestHost.Canonical,
                "NT51950", FirmwareInspectionWorkflow.CtrlRamReplace,
                [
                    new FirmwareInspectionSnapshotInput(
                        CompositionSlotIds.ReplaceBase,
                        basePath,
                        CtrlRamRequest: new CtrlRamInspectionRequest(IcNumberSelectionTokens.SingleChip),
                        AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
                    new FirmwareInspectionSnapshotInput(
                        replacementSlot.SlotId,
                        replacementPath,
                        AddressSpaceId: replacementSlot.AddressSpaceId),
                ],
                path => path == basePath ? baseBytes : replacementBytes);

        AssertExtensionError(results, replacementSlot.SlotId, replacementPath);
    }

    private static void AssertExtensionError(
        IReadOnlyList<FirmwareInspectionSnapshotResult> results,
        string inspectionId,
        string selectedPath)
    {
        AuthoringInputSlotStatus status = Assert.IsType<AuthoringInputSlotStatus>(
            results.Single(result => result.InspectionId == inspectionId)
                .Inspection.InputSlotStatus);
        Assert.Equal(AuthoringSlotLifecycle.Error, status.InspectionLifecycle);
        Assert.Equal(InputArtifactInspectionIssueCodes.ExtensionNotAccepted, status.InspectionIssueCode);
        Assert.Equal(selectedPath, status.SelectedPathHint);
        Assert.True(status.BlocksBuild);
        Assert.Null(status.FileStamp);
        Assert.True(status.AcceptedBytes is null);
    }

    /// <summary>Creates a single-IC TP image with its original marker and count.</summary>
    internal static byte[] CreateSingleIcTp()
    {
        byte[] tp = new byte[0x40000];
        tp[0] = 0xA7;
        tp[1] = 0x58;
        tp[0x17] = 1;
        "\0NVT"u8.CopyTo(tp.AsSpan(0xFFC));
        return tp;
    }
}
