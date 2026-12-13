namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class BootstrapCliBoundaryTests
{
    /// <summary>Commands share option parsing and report delivery. Capabilities supply profile summaries.</summary>
    [Fact]
    public void CliCommandsUseSharedParsingAndDelivery()
    {
        string cli = ReadProjectCode("Cli");
        string root = ReadTypeBody(cli, "CliApplication");
        string merge = ReadTypeBody(cli, "MergeCliCommandHandler");
        string replace = ReadTypeBody(cli, "ReplaceCliCommandHandler");
        foreach (string command in new[] { root, merge, replace })
        {
            AssertContainsAll(command, "CliOptionParser", "ParsedCliOptions");
            Assert.Matches(@"\bCliCompositionRunSupport\s*\.\s*WriteReportJsonAsync\b", command);
            Assert.DoesNotMatch(@"\bnew\s+ParsedCliOptions\b|\b(?:File|CompositionRunReportJson)\s*\.", command);
        }
        AssertContainsAll(root, "GetStandardMergeProfileSummaries", "IsMissing");
        AssertDoesNotContainAny(root, "GetDpReplaceProfileSummaries", "BuiltInStandardMergeProfiles",
            "BuiltInReplaceProfiles", "CompositionProfileDefinition", "CompositionProfileCompiler");
        Assert.Contains("AcceptedCompositionExecutionRequest", merge, StringComparison.Ordinal);
        AssertDoesNotContainAny(merge, "CompositionRunService", "CompositionRunRequest", "CompileLogicalOutput");
        AssertContainsAll(replace, "CliFixedWorkflowInputReader", "GetDiscoveryDisplayFromAcceptedBase");
        Assert.DoesNotMatch(@"\b(?:GetDiscoveryDisplay|GetAuthoringCatalog)\b", replace);
    }

    /// <summary>Verifies the Replace command uses the shared CLI run lifecycle.</summary>
    [Fact]
    public void ReplaceCommandsShareRunLifecycle()
    {
        string support = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.RunSupport.cs");
        string ctrlRam = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.CtrlRam.cs");

        Assert.Contains("private static async Task<int> CompleteReplaceRunAsync", support, StringComparison.Ordinal);
        Assert.Contains("EnsureOutputDoesNotAliasInputs", support, StringComparison.Ordinal);
        Assert.Contains("EnsureReportDoesNotAliasProtectedPaths", support, StringComparison.Ordinal);
        Assert.Contains("PrintCompositionRunResultAsync", support, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(ctrlRam, "CompleteReplaceRunAsync("));
        Assert.DoesNotContain("EnsureOutputDoesNotAliasInputs", ctrlRam, StringComparison.Ordinal);
        Assert.DoesNotContain("output file already exists", ctrlRam, StringComparison.Ordinal);
        Assert.DoesNotContain("WriteWorkbenchReportFileIfRequestedAsync", ctrlRam, StringComparison.Ordinal);
        Assert.DoesNotContain("PrintCompositionRunResultAsync", ctrlRam, StringComparison.Ordinal);
        Assert.DoesNotContain("EnsureReportDoesNotAliasProtectedPaths", ctrlRam, StringComparison.Ordinal);
        Assert.Contains("services.CtrlRamAuthoring.PrepareSession", ctrlRam, StringComparison.Ordinal);
        Assert.Contains("services.Execution", ctrlRam, StringComparison.Ordinal);
        Assert.Contains(".ExecuteAsync(", ctrlRam, StringComparison.Ordinal);
        Assert.Contains("ResolveAcceptedOutput", ctrlRam, StringComparison.Ordinal);
        Assert.DoesNotContain("GetReplaceDefaultOutputFileName", ctrlRam, StringComparison.Ordinal);
    }

    /// <summary>Verifies v2 rule inspection admits the complete canonical contract before draft projection.</summary>
    [Fact]
    public void SavedRuleV2InspectionUsesCanonicalSchemaBeforeMaterialization()
    {
        string inspector = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2Inspector.cs");
        string draftLoader = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralMergeDraftLoader.cs");
        string admission = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.cs");
        string schema = ReadText(
            "src/NvtFwCombiner.Infrastructure/Contracts/SavedCompositionRuleV2Schema.cs");
        string infrastructureProject = ReadText(
            "src/NvtFwCombiner.Infrastructure/NvtFwCombiner.Infrastructure.csproj");

        Assert.Contains(
            "SavedRuleV2GeneralMergeDraftLoader.Load(",
            inspector,
            StringComparison.Ordinal);
        int admissionIndex = draftLoader.IndexOf(
            "SavedCompositionRuleV2Admission.ValidateGeneralMerge",
            StringComparison.Ordinal);
        int materializationIndex = draftLoader.IndexOf(
            "new GeneralMergeDraftState",
            StringComparison.Ordinal);
        Assert.True(admissionIndex >= 0);
        Assert.True(materializationIndex > admissionIndex);
        Assert.DoesNotContain(
            "SavedRuleV2GeneralMergeInitializerLoader.Parse",
            draftLoader,
            StringComparison.Ordinal);
        Assert.Contains(
            "SavedCompositionRuleV2Schema.IsValid",
            admission,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "TopLevelProperties",
            admission,
            StringComparison.Ordinal);
        Assert.Contains(
            "ProfileBundleSchemaValidator.IsInstanceValid",
            schema,
            StringComparison.Ordinal);
        Assert.Contains(
            @"..\..\docs\contracts\saved-composition-rule-v2.schema.json",
            infrastructureProject,
            StringComparison.Ordinal);
    }

    /// <summary>Verifies Replace CLI no longer owns a legacy profile compiler or selector adapter.</summary>
    [Fact]
    public void ReplaceCliUsesWorkbenchCompiledArtifactsOnly()
    {
        string handler = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.cs");

        Assert.DoesNotContain("RunDpReplaceAsync", handler, StringComparison.Ordinal);
        Assert.Contains("RunCtrlRamReplaceAsync", handler, StringComparison.Ordinal);
        Assert.DoesNotContain("RunWorkbench", handler, StringComparison.Ordinal);
        Assert.DoesNotContain("TryCompileProfile", handler, StringComparison.Ordinal);
        Assert.DoesNotContain("TryCreateIcNumberSelection", handler, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileDefinition", handler, StringComparison.Ordinal);
    }

    /// <summary>Verifies Standard Merge CLI and desktop share one compiled-resolution boundary.</summary>
    [Fact]
    public void StandardMergeRuntimeConsumesSharedCompiledResolver()
    {
        string cli = ReadText("src/NvtFwCombiner.Cli/CliApplication.StandardMerge.cs");
        string run = ReadText("src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");
        string sharedRun = run;
        string generalMergeProfile = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/BuiltInGeneralAuthoringPlanner.cs");
        string artifactClassification = ReadText(
            "src/NvtFwCombiner.Application/InputInspection/FirmwareArtifactClassificationResolver.CtrlRam.cs");
        string resolver = ReadText(
            "src/NvtFwCombiner.Application/Capabilities/CanonicalCapabilityCompiler.StandardMerge.cs");

        string[] compileSources =
        [
            .. Directory.EnumerateFiles(
                    Path.Combine(Root.FullName, "src"),
                    "*.cs",
                    SearchOption.AllDirectories)
                .Where(path => File.ReadAllText(path).Contains("TryCompileStandardMerge(", StringComparison.Ordinal))
                .Select(path => Path.GetRelativePath(
                    Path.Combine(Root.FullName, "src"),
                    path).Replace('\\', '/'))
                .Order(StringComparer.Ordinal),
        ];
        Assert.Equal(
            [
                "NvtFwCombiner.Application/Authoring/StandardMergeAuthoringExperience.cs",
                "NvtFwCombiner.Application/Capabilities/CanonicalCapabilityCompiler.StandardMerge.cs",
                "NvtFwCombiner.Application/InputInspection/FirmwareArtifactClassificationResolver.CtrlRam.cs",
                "NvtFwCombiner.Infrastructure/Composition/BuiltInGeneralAuthoringPlanner.cs",
            ],
            compileSources);

        foreach (string runtimeSource in new[] { generalMergeProfile, artifactClassification })
        {
            Assert.Contains("TryCompileStandardMerge", runtimeSource, StringComparison.Ordinal);
            Assert.DoesNotContain("CompositionProfileDefinition", runtimeSource, StringComparison.Ordinal);
            Assert.DoesNotContain("CompositionProfileCompiler", runtimeSource, StringComparison.Ordinal);
            Assert.DoesNotContain("ProfileCompileResult", runtimeSource, StringComparison.Ordinal);
            Assert.DoesNotContain("BuiltInStandardMergeProfiles", runtimeSource, StringComparison.Ordinal);
            Assert.DoesNotContain("NvtFwCombiner.Profiles", runtimeSource, StringComparison.Ordinal);
        }

        Assert.Equal(0, CountOccurrences(cli, "TryCompileStandardMerge("));
        Assert.Contains("services.StandardMergeAuthoring.PrepareSession(", cli, StringComparison.Ordinal);
        Assert.DoesNotContain("TryCompileStandardMerge(", run, StringComparison.Ordinal);
        Assert.Contains("ExecuteAcceptedCompositionAsync(", run, StringComparison.Ordinal);
        Assert.Equal(2, CountOccurrences(sharedRun, "AcceptedSessionExecutionInputs.CreateBindings("));
        Assert.Equal(1, CountOccurrences(generalMergeProfile, "TryCompileStandardMerge("));
        Assert.Contains("out CompiledComposition? composition", resolver, StringComparison.Ordinal);
        Assert.Contains("services.StandardMergeAuthoring.GetInputAddressSpaces", cli, StringComparison.Ordinal);
        Assert.Contains("InputOptionsByAddressSpace", cli, StringComparison.Ordinal);
        Assert.Contains("TryGetBuiltInV2StandardMergeCompilation", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateDpPerspectiveProfileForInputLength", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileCompiler.Compile", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInStandardMergeProfiles", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("NvtFwCombiner.Profiles", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("new CompositionPlan", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("new CompositionOperation", resolver, StringComparison.Ordinal);
        Assert.DoesNotContain("RunCompiledCompositionAsync", resolver, StringComparison.Ordinal);
    }

    /// <summary>Standard Merge hosts adapt compiler and bytes while Application owns readiness semantics.</summary>
    [Fact]
    public void StandardMergeReadinessSemanticsStayApplicationOwned()
    {
        string application = ReadText(
            "src/NvtFwCombiner.Application/Authoring/CompiledAuthoringWorkflow.cs");
        string authoringAdapter = ReadText(
            "src/NvtFwCombiner.Application/Authoring/StandardMergeAuthoringExperience.cs");
        string inspectionAdapter = ReadText(
            "src/NvtFwCombiner.Application/Authoring/StandardMergeAuthoringExperience.InputInspection.cs");
        string presentation = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MergePresentationViewModel.StandardMergeAuthoring.cs");

        Assert.Contains("new InputSelectionMemberReadiness", application, StringComparison.Ordinal);
        Assert.Contains("new InputSelectionNextAction", application, StringComparison.Ordinal);
        foreach (string adapter in new[] { authoringAdapter, inspectionAdapter })
        {
            Assert.DoesNotContain("new InputSelectionMemberReadiness", adapter, StringComparison.Ordinal);
            Assert.DoesNotContain("new InputSelectionNextAction", adapter, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("File.Exists", presentation, StringComparison.Ordinal);
        Assert.DoesNotContain("FileInfo", presentation, StringComparison.Ordinal);
        Assert.DoesNotContain("TryCompileStandardMerge", presentation, StringComparison.Ordinal);
        Assert.DoesNotContain("new InputSelectionMemberReadiness", presentation, StringComparison.Ordinal);
    }
}
