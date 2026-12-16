namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class BootstrapCliBoundaryTests
{
    /// <summary>Verifies CLI and Workbench share the Application-owned single-run automatic Build gate.</summary>
    [Fact]
    public void BootstrapUsesOneAutomaticBuildExecutionGate()
    {
        string bootstrapSource = ReadBootstrapSources();
        string cli = ReadText("src/NvtFwCombiner.Cli/CliApplication.StandardMerge.cs");
        string abCliRouter = ReadText("src/NvtFwCombiner.Cli/CliApplication.cs");
        string abCliHandler = ReadText("src/NvtFwCombiner.Cli/AbMergeCliCommandHandler.cs");
        string abExecution = ReadText(
            "src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");
        string runner = abExecution;
        string applicationExecution = ReadText(
            "src/NvtFwCombiner.Application/Composition/AcceptedSessionCompositionExecution.cs");
        int cliCalls = CountOccurrences(cli, ".PreviewOrBuildAsync(");
        int runnerCalls = CountOccurrences(runner, ".PreviewOrBuildAsync(");

        Assert.DoesNotContain("CompositionRunExecutionSupport", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("BuildWithInternalPreviewAsync", bootstrapSource, StringComparison.Ordinal);
        Assert.Equal(0, cliCalls);
        Assert.Equal(0, runnerCalls);
        Assert.Equal(1, CountOccurrences(applicationExecution, ".PreviewOrBuildAsync("));
        Assert.Contains("AbMergeCliCommandHandler.RunAsync", abCliRouter, StringComparison.Ordinal);
        Assert.DoesNotContain(".PreviewOrBuildAsync(", abCliRouter, StringComparison.Ordinal);
        Assert.Contains("services.AbMergeAuthoring.PrepareSession", abCliHandler, StringComparison.Ordinal);
        Assert.Contains(".ExecuteAsync(", abCliHandler, StringComparison.Ordinal);
        Assert.Contains("AcceptedCompositionExecutionRequest",
            ReadText("src/NvtFwCombiner.Cli/CliCompositionRunSupport.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("RunAbMergeForCliAsync", abCliHandler, StringComparison.Ordinal);
        Assert.DoesNotContain("RunAbMergeAsync(", abExecution, StringComparison.Ordinal);
        Assert.DoesNotContain("RunAbMergeWithProgressAsync(", abExecution, StringComparison.Ordinal);
        Assert.Contains("ExecuteAcceptedCompositionAsync", abExecution, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(runner, "AcceptedSessionExecutionInputs.CreateBindings"));
        Assert.Contains("AcceptedSessionCompositionExecution.ExecuteAsync", runner, StringComparison.Ordinal);
        Assert.DoesNotContain(".PreviewOrBuildAsync(", abCliHandler, StringComparison.Ordinal);
        Assert.Contains("CompositionRunProgressFeed progress", applicationExecution, StringComparison.Ordinal);
        Assert.Equal(0, CountOccurrences(bootstrapSource, ".PreviewOrBuildAsync("));
        Assert.DoesNotContain("WithApprovedPreviewToken", bootstrapSource, StringComparison.Ordinal);
    }

    /// <summary>Verifies Replace CLI routes only through the registered Workbench/V2 paths.</summary>
    [Fact]
    public void BootstrapReplaceCliRetiresLegacyProfileExecutionPath()
    {
        string root = ReadText("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.cs");

        Assert.Contains("internal static async Task<int> RunAsync", root, StringComparison.Ordinal);
        Assert.DoesNotContain("RunDpReplaceAsync", root, StringComparison.Ordinal);
        Assert.Contains("RunCtrlRamReplaceAsync", root, StringComparison.Ordinal);
        Assert.DoesNotContain("RunWorkbench", root, StringComparison.Ordinal);
        Assert.DoesNotContain("FixedInputOptionsByAddressSpace", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static bool TryCreateBindings", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static bool TryCreateIcNumberSelection", root, StringComparison.Ordinal);
        Assert.DoesNotContain("private static bool TryFindReplaceProfile", root, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileDefinition", root, StringComparison.Ordinal);
        Assert.DoesNotContain("CompositionProfileCompiler", root, StringComparison.Ordinal);
        Assert.DoesNotContain("BuiltInReplaceProfiles", root, StringComparison.Ordinal);
        foreach (string retiredFile in new[]
                 {
                     "ReplaceCliCommandHandler.Bindings.cs",
                     "ReplaceCliCommandHandler.IcNumbers.cs",
                     "ReplaceCliCommandHandler.ProfileCompile.cs",
                     "ReplaceCliCommandHandler.ProfileResolution.cs",
                 })
        {
            Assert.False(File.Exists(Path.Combine(
                Root.FullName,
                "src",
                "NvtFwCombiner.Bootstrap",
                retiredFile)));
        }
    }

    /// <summary>Verifies Merge and Replace clients use canonical workflow identities.</summary>
    [Fact]
    public void WorkflowModesUseCanonicalExperienceIds()
    {
        string bootstrapSource = ReadBootstrapSources();
        string infrastructureComposition = ReadInfrastructureCompositionSources();

        Assert.DoesNotContain("ExperienceIds.DpReplace", infrastructureComposition, StringComparison.Ordinal);
        Assert.Contains("ExperienceIds.CtrlRamReplace", infrastructureComposition, StringComparison.Ordinal);
        Assert.DoesNotContain("ExperienceIds.", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("WorkbenchReplaceModes", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("WorkbenchMergeModes", bootstrapSource, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Root.FullName, "src", "NvtFwCombiner.Bootstrap", "WorkbenchReplaceModes.cs")));
        Assert.False(File.Exists(Path.Combine(Root.FullName, "src", "NvtFwCombiner.Bootstrap", "WorkbenchMergeModes.cs")));
    }

    /// <summary>Verifies executable run id prefixes stay centralized and blocked actions never fabricate reports.</summary>
    [Fact]
    public void ApplicationOwnsAcceptedExecutionRunIdPrefixes()
    {
        string runner = ReadText(
            "src/NvtFwCombiner.Application/Composition/CompositionExecutionExperience.cs");
        string bootstrapSource = ReadBootstrapSources();

        foreach (string prefix in new[]
        {
            "ui", "ui-customized-merge", "ui-merge-ab",
            "ui-replace-ctrlram",
        })
        {
            Assert.Equal(1, CountOccurrences(runner, $"\"{prefix}\""));
        }
        Assert.DoesNotContain("private static string CreateWorkbenchReportRunId", runner, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-replace-dp", runner, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateBlockedCompositionRunResult", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateReplaceReadinessOnlyResult", bootstrapSource, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "CompositionExecutionAdapter.Results.cs")));
        Assert.DoesNotContain("CompositionExecutionAdapter", bootstrapSource, StringComparison.Ordinal);
    }

    /// <summary>Verifies clients create IC-number selections through the canonical Application parser.</summary>
    [Fact]
    public void ApplicationOwnsIcNumberSelectionConstruction()
    {
        string bootstrapSource = ReadBootstrapSources();
        string infrastructureComposition = ReadInfrastructureCompositionSources();
        string selection = ReadText("src/NvtFwCombiner.Application/Composition/IcNumberSelection.cs");

        Assert.Contains("public static IcNumberSelection FromToken", selection, StringComparison.Ordinal);
        Assert.Contains("IcNumberSelection.FromToken", infrastructureComposition, StringComparison.Ordinal);
        Assert.DoesNotContain("new IcNumberSelection", infrastructureComposition, StringComparison.Ordinal);
        Assert.DoesNotContain("IcNumberSelection", bootstrapSource, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "WorkbenchIcNumberSelections.cs")));
    }

    /// <summary>Verifies client slot aliases are Application-owned until compiler ids replace them.</summary>
    [Fact]
    public void ApplicationOwnsCompositionSlotIds()
    {
        string bootstrapSource = ReadBootstrapSources();
        string slotIds = ReadText(
            "src/NvtFwCombiner.Application/Composition/CompositionSlotIds.cs");

        Assert.Contains("public const string MergeDp = \"merge-dp\"", slotIds, StringComparison.Ordinal);
        Assert.Contains("public const string MergeTp = \"merge-tp\"", slotIds, StringComparison.Ordinal);
        Assert.Contains("public const string MergeLdc = \"merge-ldc\"", slotIds, StringComparison.Ordinal);
        Assert.Contains("public const string ReplaceBase = \"replace-base\"", slotIds, StringComparison.Ordinal);
        Assert.Contains("public const string ReplaceDp = \"replace-dp\"", slotIds, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "WorkbenchSlotIds.cs")));
        foreach (string slotLiteral in new[]
        {
            "\"merge-dp\"",
            "\"merge-tp\"",
            "\"merge-ldc\"",
            "\"replace-base\"",
            "\"replace-dp\"",
            "\"replace-ctrlram-",
        })
        {
            Assert.DoesNotContain(slotLiteral, bootstrapSource, StringComparison.Ordinal);
        }
    }

    /// <summary>Verifies the retired Bootstrap workflow-token mirror cannot return.</summary>
    [Fact]
    public void BootstrapWorkflowIdMirrorIsRetired()
    {
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "WorkbenchWorkflowIds.cs")));
    }

    /// <summary>Verifies report output-difference classifications are projected from the report contract.</summary>
    [Fact]
    public void BootstrapOutputDifferenceClassificationMirrorIsRetired()
    {
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "WorkbenchOutputDifferenceClassifications.cs")));
    }

    /// <summary>Verifies the retired Bootstrap composition-issue mirror cannot return.</summary>
    [Fact]
    public void BootstrapCompositionIssueCodeMirrorIsRetired()
    {
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Bootstrap",
            "WorkbenchCompositionIssueCodes.cs")));
    }

    /// <summary>Verifies planning/report issue codes stay centralized in Application for every typed client.</summary>
    [Fact]
    public void ApplicationOwnsCompositionPlanningIssueCodes()
    {
        string bootstrapSource = ReadBootstrapSources();
        string issueCodes = ReadText("src/NvtFwCombiner.Application/Composition/CompositionPlanningIssueCodes.cs");

        Assert.Contains("public const string GeneralMergeSourceOutOfBounds = \"ui.customized-merge.source-out-of-bounds\"", issueCodes, StringComparison.Ordinal);
        Assert.Contains("public const string ReplaceCtrlRamPostbuildCategoryUnknown = \"replace.ctrlram.postbuild-category-unknown\"", issueCodes, StringComparison.Ordinal);
        Assert.Contains("public const string InputArtifactReadFailed = \"input.artifact.read-failed\"", issueCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("\"ui.customized-merge.", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("\"ui.input.", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("\"replace.ctrlram.", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("\"replace.dp.", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("\"replace.mode.", bootstrapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("\"input.artifact.", bootstrapSource, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src/NvtFwCombiner.Bootstrap/CompositionPlanningIssueCodes.cs")));
    }

    /// <summary>Verifies v2 saved-rule validation codes stay centralized without restoring v1 codes.</summary>
    [Fact]
    public void BootstrapOwnsSavedRuleIssueCodes()
    {
        string bootstrapSource = ReadBootstrapSources();
        string issueCodes = ReadText("src/NvtFwCombiner.Infrastructure/Composition/SavedRuleIssueCodes.cs");
        string bootstrapWithoutIssueCodes = bootstrapSource.Replace(issueCodes, string.Empty, StringComparison.Ordinal);

        Assert.Contains(
            "public const string SchemaVersionUnsupported =",
            issueCodes,
            StringComparison.Ordinal);
        Assert.Contains(
            "public const string V2ContractInvalid = \"saved-rule.v2.contract-invalid\"",
            issueCodes,
            StringComparison.Ordinal);
        Assert.Contains(
            "public const string ProcessorDependencyUnsupported =",
            issueCodes,
            StringComparison.Ordinal);
        Assert.DoesNotContain("PropertyUnknown", issueCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("OperationFragmentProcessorDependencyUnsupported", issueCodes, StringComparison.Ordinal);
        Assert.DoesNotContain("\"saved-rule.", bootstrapWithoutIssueCodes, StringComparison.Ordinal);
    }

    /// <summary>Verifies General mapping text parsing uses the Application codec without an adapter mirror.</summary>
    [Fact]
    public void GeneralRangeTextUsesApplicationCodecDirectly()
    {
        string production = ReadProductionSources();
        string applicationCodec = ReadText(
            "src/NvtFwCombiner.Application/Authoring/AuthoringByteRangeCodec.cs");

        Assert.Contains("public static bool TryParseNonNegativeLong", applicationCodec, StringComparison.Ordinal);
        Assert.Contains("public static string FormatHex", applicationCodec, StringComparison.Ordinal);
        Assert.DoesNotContain("BootstrapRangeText", production, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(
            Root.FullName,
            "src",
            "NvtFwCombiner.Infrastructure",
            "Composition",
            "BootstrapRangeText.cs")));
    }

}
