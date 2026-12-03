// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains source-independent refusals and rejects artifacts from the other source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>A missing replacement or truncated DiffDLM retains the complete existing refusal.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamPublicHostInputRefusalsMatchV2(bool truncatedDiff)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-input-refusal");
        (Dictionary<string, byte[]> inputs, Dictionary<string, string> paths) = CtrlRamHostRefusalInputs(workspace, truncatedDiff);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51926", "cascade", paths, inputs);
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51926", "cascade", paths, inputs);

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.NotEmpty(expected.Issues);
        Assert.Contains(expected.Issues, issue => issue.Code == (truncatedDiff
            ? CompositionIssueCodes.InputAddressSpaceLengthMismatch : CompositionPlanningIssueCodes.InputArtifactReadFailed));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.Issues, actual.Issues, "Issues"));
    }

    /// <summary>All five AB families retain count and incomplete-reference refusal categories.</summary>
    [Theory]
    [InlineData("NT51919", "nt51929-fw200-single-auto-prj-594-20260717", false)]
    [InlineData("NT51919", "nt51929-fw200-single-auto-prj-594-20260717", true)]
    [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", false)]
    [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", true)]
    [InlineData("NT51932", "nt51929-fw200-single-auto-prj-594-20260717", false)]
    [InlineData("NT51932", "nt51929-fw200-single-auto-prj-594-20260717", true)]
    [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", false)]
    [InlineData("NT51950", "nt51950-fw200-single-auto-prj-676-20260717", true)]
    [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", false)]
    [InlineData("NT51951", "nt51951-fw200-single-auto-prj-695-20260718", true)]
    public async Task AbCtrlRamPublicHostDamagedReferenceRefusalsMatchV2(string ic, string caseId, bool shortReference)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-ctrlram-reference-refusal");
        Dictionary<string, byte[]> inputs = AbCtrlRamHostInputs(ic, "single", caseId);
        DamageCtrlRamHostReference(ic, inputs, shortReference);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs, new AbCtrlRamDraftState());
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs, new AbCtrlRamDraftState());

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.NotEmpty(expected.Issues);
        Assert.Equal(expected.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal),
            actual.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
        Assert.DoesNotContain(actual.Issues, static issue => issue.Code == CanonicalCapabilityCompilationContract.SourceMismatchIssueCode);
    }

    /// <summary>Selecting Cascade for a Single AB reference preserves the existing count or length refusal.</summary>
    [Theory]
    [InlineData("NT51919", "cascade_2to8", "nt51929-fw200-single-auto-prj-594-20260717")]
    [InlineData("NT51929", "cascade_2to8", "nt51929-fw200-single-auto-prj-594-20260717")]
    [InlineData("NT51932", "cascade_2to8", "nt51929-fw200-single-auto-prj-594-20260717")]
    [InlineData("NT51950", "cascade", "nt51950-fw200-single-auto-prj-676-20260717")]
    [InlineData("NT51951", "cascade", "nt51951-fw200-single-auto-prj-695-20260718")]
    public async Task AbCtrlRamPublicHostSelectionCountRefusalMatchesV2(string ic, string number, string caseId)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-ctrlram-selection-count");
        Dictionary<string, byte[]> inputs = AbCtrlRamHostInputs(ic, "single", caseId);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);

        CtrlRamAuthoringSessionPreparation expected = v2.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs, new AbCtrlRamDraftState());
        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, number, paths, inputs, new AbCtrlRamDraftState());

        Assert.False(expected.Succeeded);
        Assert.False(actual.Succeeded);
        Assert.Equal(expected.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal),
            actual.Issues.Select(static issue => issue.Code).Distinct().Order(StringComparer.Ordinal));
        Assert.DoesNotContain(actual.Issues, static issue => issue.Code == CanonicalCapabilityCompilationContract.SourceMismatchIssueCode);
    }

    /// <summary>Both directions of source mixing still refuse with the unchanged source-mismatch code.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CtrlRamPublicHostRejectsForeignSourceArtifact(bool icArtifact)
    {
        (CompiledComposition expected, CompiledComposition actual) = CompileBankIdentityComparison();
        (CapabilityRouteIdentity identity, IcRuleSelection _) = BankProofSelection("NT51919", "2-8-ic");
        CompositionHostServices host = await CtrlRamHostAsync(!icArtifact);
        ResolvedCapabilityRoute route = Assert.IsType<ResolvedCapabilityRoute>(host.Catalog.ResolveDynamicRoute(identity.RouteId).Route);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
            route.BindCompilation(icArtifact ? actual : expected));

        Assert.Equal(CanonicalCapabilityCompilationContract.SourceMismatchIssueCode, refusal.Code);
    }

    private static (Dictionary<string, byte[]> Inputs, Dictionary<string, string> Paths) CtrlRamHostRefusalInputs(
        TempWorkspace workspace, bool truncatedDiff)
    {
        Dictionary<string, byte[]> inputs = CtrlRamHostInputs("nt51926-fw141-cascade2-auto-prj-597-20260717", 0x40000);
        inputs["replace-ctrlram-diff"] = [0xA5];
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        if (!truncatedDiff)
        {
            _ = paths.Remove("replace-ctrlram-diff");
            _ = inputs.Remove("replace-ctrlram-diff");
            _ = inputs.Remove("replace-ctrlram-normal");
        }
        return (inputs, paths);
    }

    private static void DamageCtrlRamHostReference(string ic, Dictionary<string, byte[]> inputs, bool shortReference)
    {
        byte[] bytes = inputs[CompositionSlotIds.ReplaceBase];
        if (shortReference)
        {
            inputs[CompositionSlotIds.ReplaceBase] = bytes[..^1];
            return;
        }
        V2BuiltInFirmwareSource source = new();
        CapabilityRouteIdentity identity = source.ResolveAbReferenceRoute(ic, "single").Require();
        BuiltInAbCtrlRamRoute route = source.ReadAbCtrlRamRoute(identity,
            new NvtFwCombiner.Domain.Firmware.FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, bytes)).Require();
        int bankStart = bytes.Length / 2;
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(bytes.AsSpan(bankStart),
            route.Layout.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution, out FirmwareConfigMetadata metadata, out _));
        bytes[checked(bankStart + (int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 2;
    }
}
