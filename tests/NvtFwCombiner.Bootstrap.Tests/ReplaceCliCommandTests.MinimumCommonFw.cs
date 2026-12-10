// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    /// <summary>CLI and headless UI inspection carry the same selector refusal before execution.</summary>
    [Fact]
    public async Task CommonFwBelowIcMinimumHasTheSameCliAndInspectionRefusal()
    {
        using TempWorkspace workspace = TempWorkspace.Create("minimum-common-fw");
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(1, 255, 255);
        string basePath = workspace.Write("base.bin", reference);
        string nfPath = workspace.Write("nf.bin", [0xA5]);
        BuiltInCtrlRamAuthoringAdapter adapter = new(BootstrapTestHost.Canonical.Catalog, BootstrapTestHost.Canonical.Projection);
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = basePath,
            ["replace-ctrlram-nf"] = nfPath,
        };
        CtrlRamAuthoringCompilation inspection = adapter.ResolveForInspection("NT51929", "single", paths, null,
            new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = reference,
                ["replace-ctrlram-nf"] = [0xA5],
            });

        CliRunResult cli = await RunCliAsync(["ctrlram-replace", "preview", "--profile", "NT51929",
            "--ic-num", "single", "--base", basePath, "--ctrlram", $"replace-ctrlram-nf={nfPath}"]);

        CompositionIssue issue = Assert.Single(inspection.Issues,
            static item => item.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported, issue.Code);
        Assert.Equal("NT51929 Common FW 1.255.255 is below the minimum supported version 2.0.0.", issue.Message);
        Assert.Null(inspection.Capability);
        Assert.NotEqual(0, cli.ExitCode);
        Assert.Contains(issue.Code, cli.Error, StringComparison.Ordinal);
        Assert.Contains(issue.Message, cli.Error, StringComparison.Ordinal);
    }

    /// <summary>The single-profile display shortcut cannot admit a readable version below the IC floor.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void CommonFwBelowIcMinimumCannotSelectTheSingleProfileForInspection(string icId)
    {
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 1, 255, 255);

        bool selected = BuiltInFirmwareInspection.TryResolvePostbuildProfileFromAcceptedBaseForDisplay(
            BootstrapTestHost.Canonical.Projection, icId, reference,
            out LegacyCombinerPostbuildProfile? profile, out string? version);
        CtrlRamInspectionDisplay display = BootstrapTestHost.Canonical.FirmwareInspection.ProjectCtrlRamInspectionDisplay(
            icId, "single", BuiltInFirmwareInspection.ReadFirmwareConfigMetadata(
                BootstrapTestHost.Canonical.Projection, icId, reference));

        Assert.False(selected);
        Assert.Null(profile);
        Assert.Equal("1.255.255", version);
        Assert.Equal($"{icId} Common FW 1.255.255 is below the minimum supported version 2.0.0.", display.Issue);
    }

    /// <summary>Integrity recompute retains the same typed refusal instead of claiming no recompute rule.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void CommonFwBelowIcMinimumRefusesIntegrityRecompute(string icId)
    {
        BuiltInIntegrityRecomputeFactsQuery query = new(BootstrapTestHost.Canonical.Projection);
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 1, 255, 255);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            BootstrapTestHost.Canonical.Projection, icId, reference, out FirmwareConfigMetadata metadata));
        Assert.Equal("1.255.255", metadata.CommonFwVersion);

        IntegrityRecomputeFacts facts = query.Resolve(icId, "single", reference);

        Assert.Equal(IntegrityRecomputeAvailability.Unknown, facts.Availability);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported, facts.Issue?.Code);
        Assert.Equal($"{icId} Common FW 1.255.255 is below the minimum supported version 2.0.0.", facts.Issue?.Message);
    }

    /// <summary>Only a TP-overlapping General mapping needs the refused postbuild selection.</summary>
    [Theory]
    [InlineData("NT51919", 0x1FC00, true)]
    [InlineData("NT51919", 0x2000, false)]
    [InlineData("NT51929", 0x1FC00, true)]
    [InlineData("NT51929", 0x2000, false)]
    [InlineData("NT51932", 0x1FC00, true)]
    [InlineData("NT51932", 0x2000, false)]
    [InlineData("NT51950", 0x22C00, true)]
    [InlineData("NT51950", 0x2000, false)]
    [InlineData("NT51951", 0x22C00, true)]
    [InlineData("NT51951", 0x2000, false)]
    public void CommonFwBelowIcMinimumBlocksOnlyTpTouchingGeneralMappings(
        string icId, long targetStart, bool expectedTouchesTp)
    {
        bool selected = BuiltInCommonFwSelector.TrySelect(icId, true, "1.255.255",
            out BuiltInCommonFwSelection? selection, out CompositionIssue? selectionIssue);
        Assert.True(BuiltInTpFlashMapCatalog.TryFind(icId, out TpFlashMapProfile? map));
        IcNumberSelection number = IcNumberSelection.FromToken("single");
        IReadOnlyList<TpFlashMapRegion> regions = BuiltInTpFlashMapCatalog.GetRegionsOf(map, number, null);
        ExplicitMapping mapping = new("patch", 0, ExplicitMappingOperationKind.ReplaceRange,
            "patch-input", new ByteRange(0, 1), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(targetStart, 1), OverlapPolicy.Reject, alignment: 1, reason: "General TP overlap regression.");

        LegacyCombinerPostbuildCommandPlan? plan = BuiltInGeneralAuthoringPlanner.TryPlanGeneralReplacePostbuild(
            icId, number, 0x40000, regions, [mapping], selected, selection?.PostbuildProfile,
            selectionIssue, out bool touchesTp, out CompositionIssue? issue);

        Assert.False(selected);
        Assert.Null(plan);
        Assert.Equal(expectedTouchesTp, touchesTp);
        Assert.Equal(expectedTouchesTp ? selectionIssue : null, issue);
    }
}
