namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Feature-scoped ApplicationBoundaryTests repository checks.</summary>
public sealed partial class ApplicationBoundaryTests
{
    /// <summary>Accepted immutable sessions enter the Application run service through one owner.</summary>
    [Fact]
    public void AcceptedSessionExecutionIsOwnedByApplication()
    {
        string application = ReadText(
            "src/NvtFwCombiner.Application/Composition/AcceptedSessionCompositionExecution.cs");
        string execution = ReadText(
            "src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");
        string request = ReadText(
            "src/NvtFwCombiner.Application/Composition/AcceptedCompositionExecutionRequest.cs");
        string destination = ReadText(
            "src/NvtFwCombiner.Infrastructure/Files/ProtectedCompositionDestinationProvider.cs");

        string session = ReadText("src/NvtFwCombiner.Application/Authoring/ActiveSessionSnapshot.cs");
        string general = ReadText("src/NvtFwCombiner.Application/Authoring/AuthoringSessionState.GeneralMergePreparation.cs");
        AssertContainsAll(application, "CompositionRunService", "AcceptedInspection = inspected?.Inspection",
            "InputArtifactBinding[] CreateBindings(", "CompiledSlotId = slotId");
        Assert.Equal(1, CountOccurrences(session, "AcceptedSessionExecutionInputs.CreateBindings("));
        AssertContainsAll(general, "AcceptedSessionExecutionInputs.CreateCompiledBinding(",
            "planned.AddressSpaceId, row.SourceReference", "selectionId: row.MappingId", "acceptedInputs: bindings.AsReadOnly()");
        AssertDoesNotContainAny(application + general, "Path.GetFullPath(planned.ArtifactId)",
            "CreateGeneralBindings(", "AcceptedArtifactReader");
        Assert.Equal(1, CountOccurrences(application, "CompositionRunRequest request = new("));
        AssertContainsAll(execution,
            "internal sealed class CompositionExecutionExperience : ICompositionExecution",
            "AcceptedSessionExecutionInputs.Create(", "AcceptedSessionCompositionExecution.ExecuteAsync", "GetAcceptedAbMergeTopologySelection",
            "ICompositionExecutionDestinationProvider",
            "ExperienceIds.StandardMerge =>", "ExperienceIds.AbMerge =>", "ExperienceIds.GeneralMerge =>",
            "ExperienceIds.CtrlRamReplace =>");
        Assert.Equal(1, CountOccurrences(execution, ".WorkflowId switch"));
        Assert.Equal(1, CountOccurrences(execution, "AcceptedSessionExecutionInputs.Create("));
        AssertDoesNotContainAny(execution, "CanonicalCapabilityCompilerAdapter", "ResolveAbMergeTopologySelection");
        AssertDoesNotContainAny(request, "AcceptedCompositionExecutionRoute", "SlotPaths", "AbMergeTopologyToken");
        foreach (string client in new[] { ReadProjectCode("Cli"), ReadProjectCode("Presentation.Avalonia") })
        {
            AssertContainsAll(client, "AcceptedCompositionExecutionRequest", "ExecuteAsync");
            AssertDoesNotContainAny(client, "AcceptedSessionExecutionInputs", "CompositionExecutionExperience", "PreviewOrBuildAsync(");
        }
        AssertContainsAll(destination, "ICompositionExecutionDestinationProvider");
        Assert.Empty(Directory.EnumerateFiles(
            Path.Combine(Root.FullName, "src", "NvtFwCombiner.Bootstrap"),
            "CompositionExecutionAdapter*.cs",
            SearchOption.TopDirectoryOnly));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "ProtectedCompositionOutputWriter.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "ProtectedCompositionDeliveryWriter.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "AcceptedAuthoringSessionBinding.cs")));
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "CompiledCompositionInputBindingFactory.cs")));
    }
}
