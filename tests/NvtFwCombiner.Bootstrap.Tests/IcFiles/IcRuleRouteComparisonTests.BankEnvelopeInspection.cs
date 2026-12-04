// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank inspection on an admitted reference extending beyond its layout template.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>A legal longer AB reference retains all V2 inspection findings through the public hosts.</summary>
    [Fact]
    public async Task IcBankEnvelopeInspectionMatchesV2()
    {
        using TempWorkspace workspace = TempWorkspace.Create("bank-envelope-inspection");
        Dictionary<string, byte[]> inputs = await SyntheticAbCtrlRamHostInputsAsync("NT51950", 1, workspace);
        byte[] seed = inputs[CompositionSlotIds.ReplaceBase];
        byte[] reference = [.. seed, seed[^1]];
        inputs[CompositionSlotIds.ReplaceBase] = reference;
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        AbCtrlRamDraftState draft = new(AbCtrlRamBankSelection.Both);
        ActiveSessionSnapshot expectedSession = PrepareCtrlRamHost(v2, "NT51950", "single", paths, inputs, draft);
        ActiveSessionSnapshot actualSession = PrepareCtrlRamHost(current, "NT51950", "single", paths, inputs, draft);
        ResolvedCapability left = Assert.IsType<ResolvedCapability>(expectedSession.ExactCapability);
        ResolvedCapability right = Assert.IsType<ResolvedCapability>(actualSession.ExactCapability);
        IPhysicalCompilationContext context = right.CompiledComposition.V2Details.Provenance.PhysicalContext;
        _ = Assert.IsType<IReferenceBankCompilationContext>(context.BankReference, exactMatch: false);
        SourceEnvelopeExtent envelope = Assert.IsType<SourceEnvelopeExtent>(context.SourceEnvelope);
        Assert.Equal(reference.LongLength, envelope.ActualOutputLength);
        Assert.True(envelope.ActualOutputLength > envelope.LayoutTemplateCapacity);
        Assert.DoesNotContain(reference.LongLength, envelope.ExpectedOuterLengths);

        FirmwareInspectionBatchResult expected = await v2.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            "NT51950", MetadataBatchInputs(ExperienceIds.CtrlRamReplace, paths, expectedSession, "single"),
            TestContext.Current.CancellationToken);
        FirmwareInspectionBatchResult actual = await current.FirmwareInspectionExperience.InspectFirmwareBatchAsync(
            "NT51950", MetadataBatchInputs(ExperienceIds.CtrlRamReplace, paths, actualSession, "single"),
            TestContext.Current.CancellationToken);

        CompiledInputArtifactInspectionResult expectedInspection = Assert.IsType<CompiledInputArtifactInspectionResult>(
            expected.InspectionsById[CompositionSlotIds.ReplaceBase].InputSlotStatus?.Inspection);
        CompiledInputArtifactInspectionResult actualInspection = Assert.IsType<CompiledInputArtifactInspectionResult>(
            actual.InspectionsById[CompositionSlotIds.ReplaceBase].InputSlotStatus?.Inspection);
        Assert.False(expectedInspection.BlocksBuild);
        Assert.False(actualInspection.BlocksBuild);
        Assert.Equal(reference.LongLength, expectedInspection.ActualLength);
        Assert.Equal(reference.LongLength, actualInspection.ActualLength);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedInspection, actualInspection, "Bank.Inspection"));
        AssertMetadataBatchUsingExistingOwner(expected, actual, v2, current);
        Assert.Equal(reference.LongLength, left.CompiledComposition.Plan.OutputInitialization.Capacity);
        output.WriteLine("Synthetic longer AB reference derived from the existing V2 host helper; not Golden evidence.");
    }
}
