// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Common FW minimum regression coverage through existing owners.</summary>
public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Only selected banks contribute to the CLI and inspection Common FW floor.</summary>
    [Theory]
    [InlineData("a", AbCtrlRamBankSelection.A, 2, 1, true)]
    [InlineData("b", AbCtrlRamBankSelection.B, 1, 2, true)]
    [InlineData("a", AbCtrlRamBankSelection.A, 1, 2, false)]
    [InlineData("b", AbCtrlRamBankSelection.B, 2, 1, false)]
    [InlineData("both", AbCtrlRamBankSelection.Both, 1, 2, false)]
    [InlineData("both", AbCtrlRamBankSelection.Both, 2, 1, false)]
    public async Task CommonFwMixedBankScopeAgreesBetweenCliAndInspection(
        string token, AbCtrlRamBankSelection banks, byte aMajor, byte bMajor, bool expectedAccepted)
    {
        ArgumentNullException.ThrowIfNull(token);
        using TempWorkspace workspace = TempWorkspace.Create("minimum-common-fw-banks");
        (_, Dictionary<string, byte[]> bytes) = AbCtrlRamAuthoringTests.Inputs();
        byte[] reference = bytes[CompositionSlotIds.ReplaceBase];
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection,
            "NT51929", reference.AsSpan(0, 0x40000), out FirmwareConfigMetadata aConfig));
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection,
            "NT51929", reference.AsSpan(0x40000, 0x40000), out FirmwareConfigMetadata bConfig));
        FirmwareInspectionTestSupport.SetCommonFwVersion(reference, checked((int)aConfig.StructureStart),
            aMajor, aMajor == 1 ? byte.MaxValue : (byte)0, aMajor == 1 ? byte.MaxValue : (byte)0);
        FirmwareInspectionTestSupport.SetCommonFwVersion(reference, checked(0x40000 + (int)bConfig.StructureStart),
            bMajor, bMajor == 1 ? byte.MaxValue : (byte)0, bMajor == 1 ? byte.MaxValue : (byte)0);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, bytes);
        BuiltInCtrlRamAuthoringAdapter adapter = new(CompositionHostServices.CreateBuiltInFirmwareSource(),
            BootstrapTestHost.Canonical.Catalog, BootstrapTestHost.Canonical.Projection);

        CtrlRamAuthoringCompilation inspection = adapter.ResolveForInspection("NT51929", "single", paths,
            new AbCtrlRamDraftState(banks), bytes);
        CliRunResult cli = await RunCliAsync(["ctrlram-replace", "preview", "--profile", "NT51929",
            "--ic-num", "single", "--base", paths[CompositionSlotIds.ReplaceBase],
            "--ctrlram", $"nf={paths["replace-ctrlram-nf"]}", "--bank", token]);

        Assert.Equal(expectedAccepted, inspection.Capability is not null);
        Assert.Equal(expectedAccepted ? 0 : 1, cli.ExitCode);
        if (expectedAccepted)
        {
            Assert.Empty(inspection.Issues);
            Assert.Empty(cli.Error);
        }
        else
        {
            CompositionIssue issue = Assert.Single(inspection.Issues,
                static item => item.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported);
            Assert.Equal([CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
                CompositionPlanningIssueCodes.ReplaceCtrlRamNoMappedRegion,
                CompositionPlanningIssueCodes.ReplaceCtrlRamSourceUnavailable,
                CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput], inspection.Issues.Select(static item => item.Code));
            Assert.Contains("1.255.255 is below the minimum supported version 2.0.0", issue.Message, StringComparison.Ordinal);
            using StringWriter expectedError = new();
            await CliCompositionRunSupport.PrintIssuesAsync(expectedError, [issue]);
            string expectedFloor = Assert.Single(expectedError.ToString().Split(Environment.NewLine),
                line => line.Contains(issue.Code, StringComparison.Ordinal));
            string actualFloor = Assert.Single(cli.Error.Split(Environment.NewLine),
                line => line.Contains(issue.Code, StringComparison.Ordinal));
            Assert.Equal(expectedFloor, actualFloor);
        }
    }

    /// <summary>CLI and headless UI inspection carry the same selector refusal before execution.</summary>
    [Fact]
    public async Task CommonFwBelowIcMinimumHasTheSameCliAndInspectionRefusal()
    {
        using TempWorkspace workspace = TempWorkspace.Create("minimum-common-fw");
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(1, 255, 255);
        string basePath = workspace.Write("base.bin", reference);
        string nfPath = workspace.Write("nf.bin", [0xA5]);
        BuiltInCtrlRamAuthoringAdapter adapter = new(CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Catalog, BootstrapTestHost.Canonical.Projection);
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
        Assert.Equal(1, cli.ExitCode);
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
        ArgumentNullException.ThrowIfNull(icId);

        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 1, 255, 255);

        bool selected = BuiltInFirmwareInspection.TryResolvePostbuildProfileFromAcceptedBaseForDisplay(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference,
            out LegacyCombinerPostbuildProfile? profile, out string? version);
        CtrlRamInspectionDisplay display = BuiltInFirmwareInspection.ProjectCtrlRamInspectionDisplay(
            BootstrapTestHost.Canonical.FirmwareInspection,
            icId, "single", BuiltInFirmwareInspection.ReadFirmwareConfigMetadata(
                CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference));

        Assert.False(selected);
        Assert.Null(profile);
        Assert.Equal("1.255.255", version);
        Assert.Equal($"{icId} Common FW 1.255.255 is below the minimum supported version 2.0.0.", display.Issue);
    }

    /// <summary>Integrity recompute keeps the admitted 1.x route despite the CtrlRAM-only floor.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void CommonFwBelowIcMinimumRetainsIntegrityRecompute(string icId)
    {
        ArgumentNullException.ThrowIfNull(icId);

        BuiltInIntegrityRecomputeFactsQuery query = new(CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection);
        byte[] reference = FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 1, 255, 255);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(), BootstrapTestHost.Canonical.Projection, icId, reference, out FirmwareConfigMetadata metadata));
        Assert.Equal("1.255.255", metadata.CommonFwVersion);

        IntegrityRecomputeFacts facts = query.Resolve(icId, "single", reference);

        Assert.Equal(IntegrityRecomputeAvailability.Declared, facts.Availability);
        Assert.Null(facts.Issue);
    }

    /// <summary>The current General Replace catalog refusal is unchanged below the CtrlRAM floor.</summary>
    [Theory]
    [InlineData("NT51919", "0x1FC00")]
    [InlineData("NT51919", "0x3E020")]
    [InlineData("NT51929", "0x1FC00")]
    [InlineData("NT51929", "0x3E020")]
    [InlineData("NT51932", "0x1FC00")]
    [InlineData("NT51932", "0x3E020")]
    [InlineData("NT51950", "0x22C00")]
    [InlineData("NT51950", "0x3E020")]
    [InlineData("NT51951", "0x22C00")]
    [InlineData("NT51951", "0x3E020")]
    public void CommonFwBelowIcMinimumRetainsExistingGeneralReplaceRefusal(string icId, string targetStart)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(targetStart);

        BuiltInGeneralAuthoringPlanner planner = new(CompositionHostServices.CreateBuiltInFirmwareSource(),
            BootstrapTestHost.Canonical.Catalog, BootstrapTestHost.Canonical.Compiler, BootstrapTestHost.Canonical.Projection);
        GeneralMappingDraftState draft = GeneralTestDraftFactory.CreateReplaceDraft(
            [GeneralTestDraftFactory.ReplaceFile("patch", "patch.bin", targetStart, "0x1")]);
        Dictionary<string, long> lengths = new(StringComparer.Ordinal) { ["patch"] = 1 };
        GeneralReplaceAuthoringPlanResult supported = planner.PlanGeneralReplace(icId, "single", draft,
            FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 2, 0, 0), lengths, retainedCapability: null);
        GeneralReplaceAuthoringPlanResult low = planner.PlanGeneralReplace(icId, "single", draft,
            FirmwareInspectionTestSupport.CreateCommonFwReference(icId, 1, 255, 255), lengths, retainedCapability: null);

        Assert.Null(supported.Admission);
        Assert.Null(low.Admission);
        Assert.Null(supported.Plan);
        Assert.Null(low.Plan);
        CompositionIssue issue = Assert.Single(low.Issues);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceWorkflowNotSupported, issue.Code);
        Assert.Equivalent(supported, low, strict: true);
    }

    /// <summary>General Replace retains postbuild planning for low versions whether or not mappings touch TP.</summary>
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
    public void CommonFwBelowIcMinimumDoesNotBlockGeneralMappings(
        string icId, long targetStart, bool expectedTouchesTp)
    {
        ArgumentNullException.ThrowIfNull(icId);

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

        Assert.True(selected);
        Assert.Null(selectionIssue);
        Assert.Equal(expectedTouchesTp, touchesTp);
        Assert.Equal(expectedTouchesTp, plan is not null);
        Assert.Null(issue);
    }
}
