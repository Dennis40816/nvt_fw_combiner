namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class BootstrapCliBoundaryTests
{
    /// <summary>All four commands delegate accepted execution, report protection and delivery to one owner.</summary>
    [Fact]
    public void CommandsShareRunLifecycle()
    {
        string cli = ReadProjectCode("Cli");
        foreach (string type in new[] { "CliApplication", "AbMergeCliCommandHandler", "MergeCliCommandHandler", "ReplaceCliCommandHandler" })
        {
            string command = ReadTypeBody(cli, type);
            AssertContainsAll(command, "CliOptionParser.ParseCommandAsync(", "ParsedCliOptions", "options.RequireOption(");
            Assert.Equal(1, CountOccurrences(command, "CliCompositionRunSupport.ExecuteAsync("));
            AssertDoesNotContainAny(command, "TryParseOptions(", "record ParsedOptions", "private static bool RequireOption",
                "private static bool TryResolveIc", "private static bool TryFindProfile", "new AcceptedCompositionExecutionRequest",
                "services.Execution.ExecuteAsync", "WriteReportJsonAsync(", "await PrintRunResultAsync(", "CompleteReplaceRunAsync(");
            Assert.DoesNotMatch(@"\bnew\s+ParsedCliOptions\b|\b(?:File|CompositionRunReportJson)\s*\.", command);
        }

        string support = ReadTypeBody(cli, "CliCompositionRunSupport");
        Assert.Equal(1, CountOccurrences(support, "new AcceptedCompositionExecutionRequest("));
        AssertContainsAll(support, "services.Execution.ExecuteAsync(", "EnsureOutputDoesNotAlias(",
            "EnsureReportDoesNotAliasProtectedPaths(", "await WriteReportJsonAsync(", "await PrintRunResultAsync(",
            "CompositionAddressSpaceIds.ReferenceBase");
    }

    /// <summary>Commands share option parsing and fixed input reads. Capabilities supply profile summaries.</summary>
    [Fact]
    public void CliCommandsUseSharedParsingAndDelivery()
    {
        string cli = ReadProjectCode("Cli");
        string root = ReadTypeBody(cli, "CliApplication");
        string ab = ReadTypeBody(cli, "AbMergeCliCommandHandler");
        string merge = ReadTypeBody(cli, "MergeCliCommandHandler");
        string replace = ReadTypeBody(cli, "ReplaceCliCommandHandler");
        AssertContainsAll(ReadTypeBody(cli, "CliOptionParser"), "ParseCommandAsync(", "TryParse(", "TrySplitAssignment(", "WriteUsageAsync(");
        Assert.Contains("bool RequireOption(", ReadTypeBody(cli, "ParsedCliOptions"), StringComparison.Ordinal);
        AssertContainsAll(root, "GetStandardMergeProfileSummaries", "ResolveIc(", "FindProfile(");
        AssertDoesNotContainAny(root, "GetDpReplaceProfileSummaries", "BuiltInStandardMergeProfiles",
            "BuiltInReplaceProfiles", "CompositionProfileDefinition", "CompositionProfileCompiler");
        Assert.Contains("FindProfile(", ab, StringComparison.Ordinal);
        foreach (string command in new[] { merge, replace })
        {
            AssertContainsAll(command, "ResolveIc(", "CliOptionParser.TrySplitAssignment(");
        }
        AssertDoesNotContainAny(merge, "CompositionRunService", "CompositionRunRequest", "CompileLogicalOutput");

        string reader = ReadTypeBody(cli, "CliFixedWorkflowInputReader");
        Assert.Contains("ILocalFileStore.ReadSnapshotBytesAsync", reader, StringComparison.Ordinal);
        Assert.DoesNotContain("File.Exists(", reader, StringComparison.Ordinal);
        AssertContainsAll(ReadTypeBody(cli, "CliFixedWorkflowInputReadException"),
            "LocalFileNotFoundException", "CompositionPlanningIssueCodes.InputArtifactReadFailed");
        foreach (string command in new[] { root, ab, replace })
        {
            AssertContainsAll(command, "CliCompositionRunSupport.CheckFixedPaths(", "exception.ToIssue(");
        }
        AssertContainsAll(root, "CliFixedWorkflowInputReader.ReadSlotAsync(", "CliFixedWorkflowInputReader.ReadAsync(");
        Assert.Contains("CliFixedWorkflowInputReader.ReadAsync(", ab, StringComparison.Ordinal);
        AssertContainsAll(replace, "CliFixedWorkflowInputReader.ReadSlotAsync(", "GetDiscoveryDisplayFromAcceptedBase",
            "slot.SlotId", "slot.RegionId", "ResolveAcceptedOutput");
        Assert.DoesNotMatch(@"\b(?:GetDiscoveryDisplay|GetAuthoringCatalog)\b", replace);
        AssertDoesNotContainAny(replace, "GetReplaceDefaultOutputFileName", "EnsureOutputDoesNotAliasInputs",
            "WriteWorkbenchReportFileIfRequestedAsync", "EnsureReportDoesNotAliasProtectedPaths");
    }

    /// <summary>Verifies normal v2 rule execution admits the complete canonical contract before draft projection.</summary>
    [Fact]
    public void SavedRuleV2ExecutionUsesCanonicalSchemaBeforeMaterialization()
    {
        string handler = ReadTypeBody(ReadProjectCode("Cli"), "MergeCliCommandHandler");
        string draftLoader = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralMergeDraftLoader.cs");
        string admission = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.cs");
        string schema = ReadText(
            "src/NvtFwCombiner.Infrastructure/Contracts/SavedCompositionRuleV2Schema.cs");
        string infrastructureProject = ReadText(
            "src/NvtFwCombiner.Infrastructure/NvtFwCombiner.Infrastructure.csproj");

        AssertContainsAll(handler, "ISavedRuleAuthoring", "LoadGeneralMergeSavedRule");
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
