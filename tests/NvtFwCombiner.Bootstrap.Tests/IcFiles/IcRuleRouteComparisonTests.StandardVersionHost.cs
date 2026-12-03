// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks version-only and sub-version-only edits through public host execution.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets real references covering full-flash, TP-work, single and cascade routes.</summary>
    public static TheoryData<string, string, string, int, bool> StandardVersionHostCases()
    {
        TheoryData<string, string, string, int, bool> rows = [];
        (string Ic, string Number, string CaseId, int Length)[] references =
        [
            ("NT51917", "single", "nt51927-fw141-single-auto-prj-529-20260717", 0x40000),
            ("NT51919", "single", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000),
            ("NT51923", "single", "nt51923-fw141-single-auto-prj-662-20260717", 0x40000),
            ("NT51923", "single", "nt51923-fw141-single-auto-prj-662-20260717", 0x3C000),
            ("NT51923", "cascade", "nt51923-fw141-cascade3-auto-prj-734-20260717", 0x40000),
            ("NT51926", "single", "nt51926-fw141-single-auto-prj-747-20260717", 0x40000),
            ("NT51926", "single", "nt51926-fw200-single-auto-prj-597-20260718", 0x3C000),
            ("NT51926", "cascade", "nt51926-fw200-cascade3-auto-prj-597-20260718", 0x40000),
            ("NT51927", "single", "nt51927-fw141-single-auto-prj-529-20260717", 0x40000),
            ("NT51929", "single", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000),
            ("NT51932", "cascade_2to8", "nt51932-fw200-cascade3-auto-prj-525-20260718", 0x40000),
            ("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x40000),
            ("NT51950", "single", "nt51950-fw200-single-auto-prj-676-20260717", 0x37000),
            ("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x80000),
            ("NT51951", "single", "nt51951-fw200-single-auto-prj-695-20260718", 0x37000),
            ("NT51951", "cascade", "nt51951-fw200-cascade2-auto-prj-599-20260731", 0x80000),
        ];
        foreach ((string ic, string number, string caseId, int length) in references)
        {
            rows.Add(ic, number, caseId, length, false);
            rows.Add(ic, number, caseId, length, true);
        }
        return rows;
    }

    /// <summary>Either edit retains output parity or the explicitly declared unknown-integrity refusal.</summary>
    [Theory]
    [MemberData(nameof(StandardVersionHostCases))]
    public async Task StandardSingleFieldVersionHostKeepsV2OutputOrDeclaredIntegrityRefusal(string ic, string number, string caseId, int length, bool subVersionOnly)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(caseId);
        using TempWorkspace workspace = TempWorkspace.Create("standard-single-field-version");
        Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, length);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(inputs[CompositionSlotIds.ReplaceBase],
            CtrlRamV2RouteRegistry.ResolveBaseNvtEndFlag(ic), out FirmwareConfigMetadata original, out _));
        CtrlRamFirmwareVersionDraftState draft = subVersionOnly
            ? new(original.FirmwareVersion, unchecked((byte)(original.FirmwareSubVersion + 1)))
            : new(unchecked((byte)(original.FirmwareVersion + 1)), original.FirmwareSubVersion);

        await AssertStandardSingleFieldHostOutcomeAsync(ic, number, inputs, draft, workspace);
    }

    private async Task AssertStandardSingleFieldHostOutcomeAsync(string ic, string number, Dictionary<string, byte[]> inputs,
        CtrlRamFirmwareVersionDraftState draft, TempWorkspace workspace)
    {
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, ic, number, paths, inputs, draft);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
        IcRuleCatalog catalog = products.DynamicSource.Catalog.Require();
        IcPublishedRoute row = Assert.Single(catalog.PublishedRoutes, row => row.RouteId == capability.Identity.RouteId);
        IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(
            capability.CompiledComposition.V2Details.Provenance.Context, exactMatch: false);
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
            catalog, row, row.Publication.Selections[0],
            ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", IcFactValue.Integer(context.TopologySelection!.ChipCount)))).Value;
        IcFileError[] unknown = [.. IcMetadataProjector.UnknownIntegrityErrors(selection.Layout)];
        if (unknown.Length != 0)
        {
            CompositionHostServices current = await CtrlRamHostAsync(true);
            CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs, draft);
            Assert.False(actual.Succeeded);
            Assert.Contains(actual.Issues, issue => issue.Code == CapabilityCatalogIssueCodes.RouteUnavailable &&
                issue.Message.Contains(unknown[0].Subject!, StringComparison.Ordinal));
            output.WriteLine($"{capability.Identity.RouteId}: output comparison blocked by {unknown[0].Subject}");
            return;
        }
        await AssertCtrlRamHostRunsEqualAsync(ic, number, inputs, draft, workspace);
    }

    private static void AssertStandardVersionRunFacts(CompositionRunResult expected, CompositionRunResult actual,
        CompiledComposition composition, CtrlRamFirmwareVersionDraftState draft)
    {
        IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(composition.V2Details.Provenance.Context, exactMatch: false);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(actual.OutputBytes.Span, context.NvtEndFlagResolution,
            out FirmwareConfigMetadata backup, out int markers));
        Assert.Equal(1, markers);
        Assert.True(backup.IsFirmwareVersionBarValid);
        Assert.Equal(draft.FirmwareVersion, backup.FirmwareVersion);
        Assert.Equal(draft.FirmwareSubVersion, backup.FirmwareSubVersion);
        ValidationRunSummary validation = Assert.Single(actual.Report.Validations,
            static validation => validation.RuleId == "verify-nvt-fwconfig-backup-version");
        Assert.Equal(ValidationRunStatus.Passed, validation.Status);
        Assert.Equal(2, actual.Report.Operations.Count(static operation => operation.Kind == CompositionOperationKind.PatchScalar));
        using JsonDocument report = JsonDocument.Parse(CompositionRunReportJson.Serialize(actual));
        AssertStandardVersionReportFacts(expected, report.RootElement);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.Output, actual.Report.Output, "Output"));
        Assert.Equal(expected.Report.MapId, actual.Report.MapId);
        Assert.Equal(expected.Report.CompositionKind, actual.Report.CompositionKind);
        Assert.Equal(expected.Report.ExperienceId, actual.Report.ExperienceId);
        Assert.Equal(expected.Report.OutputNaming?.AutomaticFileName, actual.Report.OutputNaming?.AutomaticFileName);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Report.OutputNaming?.Tokens,
            actual.Report.OutputNaming?.Tokens, "Naming.Tokens"));
    }
}
