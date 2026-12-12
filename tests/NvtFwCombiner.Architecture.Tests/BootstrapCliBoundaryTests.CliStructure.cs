namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class BootstrapCliBoundaryTests
{
    /// <summary>Every composition command shares argv, accepted execution, report protection and receipts.</summary>
    [Theory]
    [InlineData("CliApplication.StandardMerge", "CliApplication.StandardMerge")]
    [InlineData("AbMergeCliCommandHandler", "AbMergeCliCommandHandler")]
    [InlineData("MergeCliCommandHandler", "MergeCliCommandHandler")]
    [InlineData("ReplaceCliCommandHandler", "ReplaceCliCommandHandler.CtrlRam")]
    public void CommandsShareRunLifecycle(string dispatchFile, string workflowFile)
    {
        string dispatch = ReadText($"src/NvtFwCombiner.Cli/{dispatchFile}.cs");
        string workflow = ReadText($"src/NvtFwCombiner.Cli/{workflowFile}.cs");
        string support = ReadText("src/NvtFwCombiner.Cli/CliCompositionRunSupport.cs");
        string parser = ReadText("src/NvtFwCombiner.Cli/CliOptionParser.cs");
        string profiles = ReadText("src/NvtFwCombiner.Cli/CliApplication.Profiles.cs");

        AssertContainsAll(dispatch, "CliOptionParser.ParseCommandAsync", "RequireOption(");
        AssertDoesNotContainAny(dispatch, "TryParseOptions(", "WriteUsageAsync(", "record ParsedOptions",
            "private static bool RequireOption", "private static bool TryResolveIc", "private static bool TryFindProfile");
        AssertContainsAll(parser, "ParseCommandAsync(", "bool RequireOption(", "TrySplitAssignment(", "WriteUsageAsync(");
        AssertContainsAll(profiles, "ResolveIc(", "FindProfile(");
        Assert.Equal(1, CountOccurrences(workflow, "CliCompositionRunSupport.ExecuteAsync("));
        AssertDoesNotContainAny(workflow, "new AcceptedCompositionExecutionRequest", "services.Execution.ExecuteAsync",
            "WriteReportJsonAsync(", "PrintRunResultAsync(", "CompleteReplaceRunAsync(");
        Assert.Equal(1, CountOccurrences(support, "new AcceptedCompositionExecutionRequest("));
        AssertContainsAll(support, "services.Execution.ExecuteAsync(", "EnsureOutputDoesNotAlias(",
            "EnsureReportDoesNotAliasProtectedPaths(", "WriteReportJsonAsync(", "PrintRunResultAsync(");
    }

    /// <summary>Replace keeps Base discovery and version choices separate from CLI formatting.</summary>
    [Fact]
    public void ReplaceCliCommandHandlerConcernsStaySplit()
    {
        string dispatch = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.cs");
        string ctrlRam = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.CtrlRam.cs");
        string result = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.Result.cs");
        string usage = ReadText("src/NvtFwCombiner.Cli/CliApplication.Usage.cs");

        AssertContainsAll(dispatch, "RunAsync", "ResolveIc(");
        AssertDoesNotContainAny(dispatch, "TryCreateBindings", "GeneralReplaceInputAddressSpaceId",
            "GeneralReplaceOperationId", "PrintRunResultAsync");
        AssertContainsAll(ctrlRam, "services.CtrlRamAuthoring.PrepareSession", "ResolveAcceptedOutput",
            "CliCompositionRunSupport.CheckFixedPaths");
        AssertDoesNotContainAny(ctrlRam, "GetReplaceDefaultOutputFileName", "EnsureOutputDoesNotAliasInputs",
            "output file already exists", "WriteWorkbenchReportFileIfRequestedAsync", "EnsureReportDoesNotAliasProtectedPaths");
        Assert.Contains("UnknownReplaceProfileAsync", result, StringComparison.Ordinal);
        AssertContainsAll(usage, "ctrlram-replace preview", "ctrlram-replace build");
        Assert.DoesNotContain("synthetic-", usage, StringComparison.Ordinal);
    }

    /// <summary>General Merge owns mapping adaptation and its distinctive failure and warning messages.</summary>
    [Fact]
    public void MergeCliCommandHandlerConcernsStaySplit()
    {
        string dispatch = ReadText("src/NvtFwCombiner.Cli/MergeCliCommandHandler.cs");
        string manualMappings = ReadText("src/NvtFwCombiner.Cli/MergeCliCommandHandler.ManualMappings.cs");
        string result = ReadText("src/NvtFwCombiner.Cli/MergeCliCommandHandler.Result.cs");
        string usage = ReadText("src/NvtFwCombiner.Cli/CliApplication.Usage.cs");
        string savedRules = ReadText("src/NvtFwCombiner.Cli/MergeCliCommandHandler.SavedRules.cs");

        AssertContainsAll(dispatch, "RunAsync", "ResolveIc(");
        AssertDoesNotContainAny(dispatch, "TryCreateMappings(", "TryParseMappingValue(", "PrintResultAsync(");
        AssertContainsAll(manualMappings, "TryCreateGeneralMergeDraft(", "TryParseMappingValue(", "CliOptionParser.TrySplitAssignment(");
        AssertContainsAll(savedRules, "TryCreateDraftFromSavedRule(", "authoring.LoadGeneralMergeSavedRule");
        AssertContainsAll(result, "PrintResultAsync(", "PrintReportIssuesAsync(");
        Assert.DoesNotContain("WriteReportAsync", result, StringComparison.Ordinal);
        AssertContainsAll(usage, "general-merge preview", "general-merge build");
    }

    /// <summary>Verifies normal v2 rule execution admits the complete canonical contract before draft projection.</summary>
    [Fact]
    public void SavedRuleV2ExecutionUsesCanonicalSchemaBeforeMaterialization()
    {
        string handler = ReadText(
            "src/NvtFwCombiner.Cli/MergeCliCommandHandler.SavedRules.cs");
        string draftLoader = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedRuleV2GeneralMergeDraftLoader.cs");
        string admission = ReadText(
            "src/NvtFwCombiner.Infrastructure/Composition/SavedCompositionRuleV2Admission.cs");
        string schema = ReadText(
            "src/NvtFwCombiner.Infrastructure/Contracts/SavedCompositionRuleV2Schema.cs");
        string infrastructureProject = ReadText(
            "src/NvtFwCombiner.Infrastructure/NvtFwCombiner.Infrastructure.csproj");

        Assert.Contains(
            "authoring.LoadGeneralMergeSavedRule",
            handler,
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

    /// <summary>Verifies the root CLI entry point stays split from command-specific handlers and formatting helpers.</summary>
    [Fact]
    public void CliApplicationConcernsStaySplit()
    {
        string root = ReadText("src/NvtFwCombiner.Cli/CliApplication.cs");
        string optionParser = ReadText("src/NvtFwCombiner.Cli/CliOptionParser.cs");
        string profiles = ReadText("src/NvtFwCombiner.Cli/CliApplication.Profiles.cs");
        string result = ReadText("src/NvtFwCombiner.Cli/CliApplication.Result.cs");
        string standardMerge = ReadText("src/NvtFwCombiner.Cli/CliApplication.StandardMerge.cs");
        string usage = ReadText("src/NvtFwCombiner.Cli/CliApplication.Usage.cs");

        Assert.Contains("RunAsync", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static async Task<int> RunStandardMergeAsync", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static async Task<int> RunProfilesAsync", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static bool TryParseOptions", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static async Task PrintRunResultAsync", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static async Task WriteUsageAsync", root, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "CliApplication.Options.cs")));
        Assert.Contains("CliOptionParser.ParseCommandAsync", standardMerge, StringComparison.Ordinal);
        Assert.Contains("internal static bool TryParse", optionParser, StringComparison.Ordinal);
        Assert.Contains("internal sealed record ParsedCliOptions", optionParser, StringComparison.Ordinal);
        Assert.Contains("private static async Task<int> RunProfilesAsync", profiles, StringComparison.Ordinal);
        Assert.Contains("GetStandardMergeProfileSummaries", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("GetDpReplaceProfileSummaries", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileDefinition", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInStandardMergeProfiles", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInReplaceProfiles", profiles, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileCompiler", profiles, StringComparison.Ordinal);
        AssertContainsAll(result, "PrintRunResultAsync(", "Status: {result.OutcomeStatus}", "Profile: {result.ProfileId}");
        Assert.Contains("internal static async Task<int> RunStandardMergeAsync", standardMerge, StringComparison.Ordinal);
        string reader = ReadText("src/NvtFwCombiner.Cli/CliFixedWorkflowInputReader.cs");
        AssertContainsAll(reader, "LocalFileNotFoundException", "ILocalFileStore.ReadSnapshotBytesAsync");
        Assert.DoesNotContain("File.Exists(", reader + standardMerge, StringComparison.Ordinal);
        AssertContainsAll(usage, "WriteUsageAsync(", "standard-merge preview", "ab-merge preview");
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
