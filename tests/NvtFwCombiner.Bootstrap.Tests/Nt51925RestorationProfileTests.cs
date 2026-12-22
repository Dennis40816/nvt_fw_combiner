using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Prepared NT51925 routes remain candidates until independent owner evidence is supplied.</summary>
public sealed class Nt51925RestorationProfileTests
{

    /// <summary>The Standard declaration admits unverified authoring while exact resolution still needs TP version bytes.</summary>
    [Fact]
    public void StandardCandidateIsExecutionAdmittedWithAuthoringAvailable()
    {
        CapabilityResolutionResult prepared = BootstrapTestHost.Canonical.Catalog.ResolveUniqueRoute(
            "NT51925", ExperienceIds.StandardMerge, "selector-free");
        CapabilityResolutionResult existing = BootstrapTestHost.Canonical.Catalog.ResolveUniqueRoute(
            "NT51926", ExperienceIds.StandardMerge, "selector-free");

        Assert.False(prepared.Succeeded);
        Assert.Equal(CapabilityCatalogIssueCodes.RouteUnavailable, prepared.Issue!.Code);
        Assert.True(existing.Succeeded);
        ResolvedCapabilityRoute declaration = Assert.Single(BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot().DynamicRoutes,
            static row => row.Identity.IcId == "NT51925" && row.Identity.WorkflowId == ExperienceIds.StandardMerge);
        Assert.Equal(CapabilityAuthoringAvailability.Available, declaration.Authoring.Value);
        CompiledComposition composition = Nt51925VersionSelectionTests.CompileStandard(Nt51925VersionSelectionTests.CreateTp(1, 4, 1));
        Assert.True(composition.IsV2StandardMergeOpenCandidate);
        Assert.Equal(2, declaration.CompilationContract.AllowedMapVariantIds.Count);
        MetadataPlanResolutionResult metadata = Assert.IsType<MetadataPlanResolutionResult>(
            ((IStandardMergeMetadataPlanQuery)BootstrapTestHost.Canonical.Compiler)
                .ResolveSourceEnvelopeMetadataPlan("NT51925", 0x40000));
        Assert.True(metadata.Succeeded);
        Assert.NotNull(metadata.MetadataPlan);
        Assert.Equal(declaration.ResolutionToken, metadata.MetadataPlan.ResolutionToken);
        MetadataPlanResolutionResult wrongLength = Assert.IsType<MetadataPlanResolutionResult>(
            ((IStandardMergeMetadataPlanQuery)BootstrapTestHost.Canonical.Compiler)
                .ResolveSourceEnvelopeMetadataPlan("NT51925", 0x30000));
        Assert.False(wrongLength.Succeeded);
        Assert.Equal(CapabilityCatalogIssueCodes.RouteUnavailable, wrongLength.Issue?.Code);
        Assert.True(existing.Capability!.ExecutionAdmitted);
        Assert.True(BootstrapTestHost.Canonical.Catalog.HasAuthorableCapability("NT51925", ExperienceIds.StandardMerge));
        Assert.Equal(CompiledCompositionEligibility.V2PlanCompiled, composition.Eligibility);
        Assert.Equal(CompiledProfilePromotionStage.ExecutableCandidate, composition.V2Details.Provenance.Promotion.Stage);
        AssertUnchangedOperationContract(existing.Capability.CompiledComposition.Plan, composition.Plan);
        Assert.True(CapabilityPublicationCoherence.IsExecutionAdmitted(composition));
    }

    /// <summary>A Standard route without a version prerequisite retains its static metadata lookup.</summary>
    [Fact]
    public void StandardMetadataWithoutMapSelectionPrerequisiteKeepsItsExistingPlan()
    {
        Assert.Null(((IStandardMergeMetadataPlanQuery)BootstrapTestHost.Canonical.Compiler)
            .ResolveSourceEnvelopeMetadataPlan("NT51926", 0x40000));
        MetadataPlanResolutionResult metadata = BootstrapTestHost.Canonical.Catalog.ResolveUniqueMetadataPlan(
            "NT51926", ExperienceIds.StandardMerge, "selector-free");
        Assert.True(metadata.Succeeded);
        Assert.NotNull(metadata.MetadataPlan);
    }

    /// <summary>Only the explicitly declared Standard candidates satisfy the unchanged execution rule.</summary>
    [Fact]
    public void StandardMergeOpenCandidateRuleAdmitsOnlyTheNt51925Route()
    {
        Assert.Equal(["NT51928BT", "NT51928BT", "NT51928BT"], BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot().Capabilities
            .Where(static row => row.CompiledComposition.IsV2StandardMergeOpenCandidate)
            .Select(static row => row.Identity.IcId));
        Assert.True(Nt51925VersionSelectionTests.CompileStandard(Nt51925VersionSelectionTests.CreateTp(2, 0, 0))
            .IsV2StandardMergeOpenCandidate);
    }

    /// <summary>The restored declaration cannot resolve any unrequested workflow.</summary>
    [Theory]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    [InlineData("general-replace")]
    [InlineData(ExperienceIds.DpReplace)]
    public void UnrequestedWorkflowsRemainUnavailable(string workflow)
    {
        CapabilityResolutionResult result = BootstrapTestHost.Canonical.Catalog.ResolveUniqueRoute(
            "NT51925", workflow, "1-ic", 0x40000);
        Assert.False(result.Succeeded);
        Assert.Equal(CapabilityCatalogIssueCodes.RouteUnavailable, result.Issue!.Code);
    }

    /// <summary>Replace uses its profile-owned static unverified name through accepted-session execution.</summary>
    [Theory]
    [InlineData("141", 0x30000)]
    [InlineData("141", 0x40000)]
    [InlineData("200", 0x30000)]
    [InlineData("200", 0x40000)]
    public async Task ReplaceAuthoringProducesStaticUnverifiedOutputName(string fw, int capacity)
    {
        using var workspace = TempWorkspace.Create("nt51925-replace-unverified");
        byte[] reference = CreateRuntimeReference(fw, capacity);
        byte[] replacement = new byte[0x120];
        replacement[0] = 0x5A;
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("reference.bin", reference),
            ["replace-ctrlram-vn"] = workspace.Write("vn.bin", replacement),
        };
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-vn"] = replacement,
        };
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        CtrlRamAuthoringSessionPreparation prepared = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            session, "NT51925", IcNumberSelectionTokens.SingleChip, paths, inputs);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        Assert.Same(accepted, session.CurrentSnapshot);
        CanonicalFormalRuntimePassThroughProcessor processor = new();
        CompositionRunResult result = await CtrlRamReplaceTestSupport.ExecuteAcceptedWithProcessorAsync(
            BootstrapTestHost.Canonical, accepted, build: false, outputPath: null,
            processor, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal("nt51925-ctrlram-replace_UNVERIFIED.bin", result.OutputFileName);
        _ = Assert.Single(processor.Requests);
        Assert.Equal(CapabilityPublicationStatus.Candidate, accepted.ExactCapability!.Publication.Value);
        Assert.Equal(CapabilityEvidenceStatus.ContractOnly, accepted.ExactCapability.Evidence.Value);
    }

    private static byte[] CreateRuntimeReference(string fw, int capacity, string ic = "NT51925", int chipCount = 1)
    {
        byte[] reference = ic == "NT51925"
            ? Nt51925MapClassificationTests.CreateReference(fw == "141" ? (byte)1 : (byte)2, capacity, fullFlash: capacity == 0x40000)
            : new byte[capacity];
        int backupStart = ic == "NT51925" ? 0x2F000 : 0x3B000;
        reference[backupStart + FirmwareConfigLayout.ChipNumberOffset] = checked((byte)chipCount);
        reference[backupStart + FirmwareConfigLayout.CommonFwMajorVersionOffset] = fw == "141" ? (byte)1 : (byte)2;
        reference[backupStart + FirmwareConfigLayout.CommonFwMinorVersionOffset] = fw == "141" ? (byte)4 : (byte)0;
        reference[backupStart + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = fw == "141" ? (byte)1 : (byte)0;
        new byte[] { 0x00, 0x4E, 0x56, 0x54 }.CopyTo(reference, backupStart + 0xFFC);
        return reference;
    }

    private static void AssertUnchangedOperationContract(CompositionPlan expected, CompositionPlan actual)
    {
        Assert.Equal(expected.OutputSpaceId, actual.OutputSpaceId);
        Assert.Equal(expected.Initializations.Select(static item =>
            (item.Kind, item.TargetSpaceId, item.FillByte, item.ReferenceSpaceId)),
            actual.Initializations.Select(static item =>
            (item.Kind, item.TargetSpaceId, item.FillByte, item.ReferenceSpaceId)));
        Assert.Equal(expected.OrderedOperations.Select(static item =>
            (item.Sequence, item.Kind, item.SourceSpaceId, item.TargetSpaceId, item.OverlapPolicy, item.FillByte)),
            actual.OrderedOperations.Select(static item =>
            (item.Sequence, item.Kind, item.SourceSpaceId, item.TargetSpaceId, item.OverlapPolicy, item.FillByte)));
        Assert.Equal(expected.OrderedOperations.Select(static item => Convert.ToHexString(item.PatchBytes.Span)),
            actual.OrderedOperations.Select(static item => Convert.ToHexString(item.PatchBytes.Span)));
    }
}
