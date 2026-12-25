namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class CanonicalCatalogBoundaryTests
{
    /// <summary>Locks runtime-reference compilation and execution to one per-run base snapshot.</summary>
    [Fact]
    public void CtrlRamRuntimeReferenceRouteReusesItsCompilationBaseSnapshot()
    {
        string context = ReadText("src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Context.cs");
        string source = ReadText("src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Source.cs");
        string ic = ReadText("src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Ic.cs");
        string icAb = ReadText("src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Ic.Ab.cs");
        string runner = ReadText("src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");
        string presentation = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ReplacePresentationViewModel.Authoring.cs");
        string authoringInspection = ReadText(
            "src/NvtFwCombiner.Application/Authoring/CtrlRamAuthoringExperience.Inspection.cs");
        string boundedRead = ReadText(
            "src/NvtFwCombiner.Application/InputInspection/CompiledInputArtifactInspectionService.cs");

        Assert.Contains("baseBytes = selectedInputBytes is null", context, StringComparison.Ordinal);
        Assert.Contains(
            "selectedInputBytes.GetValueOrDefault(CompositionSlotIds.ReplaceBase)",
            context,
            StringComparison.Ordinal);
        Assert.DoesNotContain("GetAuthoringCatalog(", presentation, StringComparison.Ordinal);
        Assert.DoesNotContain("GetAuthoringCatalog(", authoringInspection, StringComparison.Ordinal);
        Assert.Equal(
            1,
            CountOccurrences(presentation, "CtrlRamAuthoring.AdoptInspectedBatch("));
        Assert.DoesNotContain("CtrlRamAuthoring.PrepareSession(", presentation, StringComparison.Ordinal);
        Assert.DoesNotContain("AcceptedBytes", presentation, StringComparison.Ordinal);
        Assert.DoesNotContain("AcceptedByteArray", presentation, StringComparison.Ordinal);
        Assert.Contains(
            "internal static bool IsEquivalentExactCapability(",
            ReadText("src/NvtFwCombiner.Application/Authoring/CompiledAuthoringWorkflow.cs"),
            StringComparison.Ordinal);
        Assert.Contains(
            "long maximum = MaximumContentReadBytes;",
            boundedRead,
            StringComparison.Ordinal);
        Assert.Contains("FirmwareArtifactPayload referencePayload", ic, StringComparison.Ordinal);
        Assert.Contains("new(CompositionAddressSpaceIds.ReferenceBase, context.BaseBytes)", source, StringComparison.Ordinal);
        foreach (string adapter in new[] { source, ic, icAb })
        {
            Assert.DoesNotContain("File.ReadAllBytes", adapter, StringComparison.Ordinal);
        }
        Assert.Contains("session.AcceptedInputs", runner, StringComparison.Ordinal);
        Assert.Contains(
            "binding.AcceptedBytes is null",
            ReadText("src/NvtFwCombiner.Application/Composition/AcceptedSessionCompositionExecution.cs"),
            StringComparison.Ordinal);
        AssertContainsAll(ReadText("src/NvtFwCombiner.Application/Composition/CompositionRunService.Inputs.cs"),
            "binding.AcceptedBytes is { } bytes", "acceptedStamp != snapshot.Stamp");
        Assert.DoesNotContain("requiredBaseSha256", runner, StringComparison.Ordinal);
        Assert.DoesNotContain("referencePayload.Sha256", runner, StringComparison.Ordinal);
        Assert.DoesNotContain("File.ReadAllBytes", runner, StringComparison.Ordinal);
        Assert.Contains("AcceptedSessionCompositionExecution.ExecuteAsync", runner, StringComparison.Ordinal);
    }
}
