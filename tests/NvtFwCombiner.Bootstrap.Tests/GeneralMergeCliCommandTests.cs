using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Application.Composition.CompositionPlanningIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI and workbench facade tests for Customized Merge command groups.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>Persisted IDs do not become CLI aliases.</summary>
    [Fact]
    public async Task LegacyWorkflowIdIsNotACommand()
    {
        CliRunResult result = await RunCliAsync(["general-merge", "preview"]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("unknown command 'general-merge'", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Verifies an explicit arbitrary blank byte initializes every unmapped output byte.</summary>
    [Theory]
    [InlineData("0x00", 0x00)]
    [InlineData("0x5A", 0x5A)]
    [InlineData("0xFF", 0xFF)]
    public async Task GeneralMergeBuildUsesCanonicalFillByte(
        string fillText,
        int expectedFill)
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");

        CliRunResult result = await RunCliAsync([
            "customized-merge",
            "build",
            "--profile",
            "51950",
            "--size",
            "0x4",
            "--fill",
            fillText,
            "--mapping",
            $"0x0+0x1+0x2={source}",
            "--output",
            output,
            "--report",
            report,
        ]);

        Assert.Equal(0, result.ExitCode);
        GoldenAssert.AssertEqualsGolden(
            (byte[])[checked((byte)expectedFill), 0x10, 0x11, checked((byte)expectedFill)],
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(
            report,
            TestContext.Current.CancellationToken));
        Assert.Equal("customized-merge", document.RootElement.GetProperty("ExperienceId").GetString());
        Assert.DoesNotContain("general-merge", document.RootElement.GetRawText(), StringComparison.Ordinal);
        JsonElement initialization = document.RootElement.GetProperty("ImageInitialization");
        Assert.Equal("Blank", initialization.GetProperty("Kind").GetString());
        Assert.Equal(4, initialization.GetProperty("Capacity").GetInt64());
        Assert.Equal(expectedFill, initialization.GetProperty("FillByte").GetInt32());
    }

    /// <summary>Verifies the shared initializer validation rejects fill values outside one byte.</summary>
    [Theory]
    [InlineData("-1")]
    [InlineData("0x100")]
    [InlineData("not-a-byte")]
    public async Task GeneralMergeCliRejectsInvalidFillThroughCanonicalValidation(string fillText)
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);

        CliRunResult result = await RunCliAsync([
            "customized-merge",
            "preview",
            "--profile",
            "51950",
            "--size",
            "0x4",
            "--fill",
            fillText,
            "--mapping",
            $"0x0+0x0+0x1={source}",
        ]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("ui.customized-merge.fill-byte-invalid", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Capacity and fill both bind Preview and report identity.</summary>
    [Fact]
    public async Task GeneralMergePreviewIdentityIncludesCompleteInitializer()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        AuthoringMappingState[] mappings =
        [
            Mapping("customized-merge-map-1", source, "0x0", "0x0", "0x1"),
        ];

        CompositionRunResult zero = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft("0x4", mappings, "0x00"),
            build: false,
            TestContext.Current.CancellationToken);
        CompositionRunResult ff = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft("0x4", mappings, "0xFF"),
            build: false,
            TestContext.Current.CancellationToken);

        Assert.True(zero.Succeeded);
        Assert.True(ff.Succeeded);
        using var zeroReport = JsonDocument.Parse(CompositionRunReportJson.Serialize(zero));
        using var ffReport = JsonDocument.Parse(CompositionRunReportJson.Serialize(ff));
        Assert.NotEqual(
            zeroReport.RootElement.GetProperty("CompilationFingerprint").GetString(),
            ffReport.RootElement.GetProperty("CompilationFingerprint").GetString());
        Assert.Equal(
            0xFF,
            ffReport.RootElement.GetProperty("ImageInitialization")
                .GetProperty("FillByte").GetInt32());
    }

    /// <summary>Verifies Customized Merge build copies explicit source ranges over a blank output image.</summary>
    [Fact]
    public async Task GeneralMergeBuildWritesExplicitMappingsOverBlankOutput()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13, 0x14]);
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");

        CliRunResult result = await RunCliAsync([
            "customized-merge",
            "build",
            "--profile",
            "51950",
            "--size",
            "0x10",
            "--mapping",
            $"0x1+0x4+0x3={source}",
            "--output",
            output,
            "--report",
            report,
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Status: Succeeded", result.Output, StringComparison.Ordinal);
        Assert.Contains("Experience: customized-merge", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Issues:", result.Error, StringComparison.Ordinal);
        GoldenAssert.AssertEqualsGolden(
            (byte[])[0xFF, 0xFF, 0xFF, 0xFF, 0x11, 0x12, 0x13, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF],
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(
            report,
            TestContext.Current.CancellationToken));
        JsonElement root = document.RootElement;
        Assert.Equal("nt51950-customized-merge-logical-candidate", root.GetProperty("ProfileId").GetString());
        Assert.Equal("customized-merge", root.GetProperty("ExperienceId").GetString());
        Assert.Equal("Merge", root.GetProperty("CompositionKind").GetString());
        JsonElement admission = root.GetProperty("GeneralAdmission");
        Assert.Equal(JsonValueKind.Null, admission.GetProperty("SavedRuleId").ValueKind);
        Assert.Equal(JsonValueKind.Null, admission.GetProperty("SavedRule").ValueKind);
        Assert.False(admission.TryGetProperty("ExecutingParent", out _));
        JsonElement operation = Assert.Single(root.GetProperty("Operations").EnumerateArray());
        Assert.Equal("customized-merge-map-1", operation.GetProperty("OperationId").GetString());
        Assert.Equal("CopyRange", operation.GetProperty("Kind").GetString());
        Assert.Equal("Succeeded", operation.GetProperty("Status").GetString());
        Assert.Equal(1, operation.GetProperty("SourceRange").GetProperty("Start").GetInt64());
        Assert.Equal(3, operation.GetProperty("SourceRange").GetProperty("Length").GetInt64());
        Assert.Equal(4, operation.GetProperty("TargetRange").GetProperty("Start").GetInt64());
        Assert.Equal(3, operation.GetProperty("TargetRange").GetProperty("Length").GetInt64());
        JsonElement provenance = operation.GetProperty("Provenance");
        Assert.Equal("runtime-general-mapping", provenance.GetProperty("Kind").GetString());
        Assert.Equal("customized-merge-map-1", provenance.GetProperty("SourceId").GetString());
    }

    /// <summary>Manual CLI rows retain the same row identity, code and cause as the window draft.</summary>
    [Fact]
    public async Task InvalidSecondMappingPrintsTheAuthoringIssue()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string first = workspace.Write("first.bin", new byte[16]);
        string second = workspace.Write("second.bin", [1]);
        GeneralMergeDraftPreparation draft = BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeDraft(
            "0x100", null, [Mapping("customized-merge-map-1", first, "0", "0", "0x10"),
                Mapping("customized-merge-map-2", second, "0", "0", "0")]);
        CompositionIssue issue = Assert.Single(draft.Issues);
        Assert.Equal(GeneralMergeRangeInvalid, issue.Code);
        Assert.Equal("customized-merge-map-2", issue.OperationId);
        Assert.Contains("Range length must be a positive", issue.Message, StringComparison.Ordinal);

        CliRunResult run = await RunCliAsync(["customized-merge", "build", "--profile", "NT51929", "--size", "0x100",
            "--mapping", $"0+0+0x10={first}", "--mapping", $"0+0+0={second}"]);

        Assert.Equal(64, run.ExitCode);
        Assert.Contains($"{issue.Code}: {issue.Message}", run.Error, StringComparison.Ordinal);
        Assert.Contains("customized-merge-map-2", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("customized-merge-map-1", run.Error, StringComparison.Ordinal);
    }

    /// <summary>A syntax error follows earlier draft issues and never admits a partial draft.</summary>
    [Theory]
    [InlineData("0", null, GeneralMergeInitializerIssueCodes.CapacityInvalid, 1)]
    [InlineData("16", "0+0+0", GeneralMergeRangeInvalid, 2)]
    [InlineData("16", "0+0+1", null, 2)]
    public async Task MalformedMappingPreservesEarlierIssues(string size, string? first, string? earlierIssue, int row)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [1]);
        string[] prefix = first is null ? [] : ["--mapping", $"{first}={source}"];
        CliRunResult run = await RunCliAsync(["customized-merge", "preview", "--profile", "NT51929", "--size", size,
            .. prefix, "--mapping", $"0+0={source}"]);

        Assert.Equal(64, run.ExitCode);
        Assert.Empty(run.Output);
        string[] errors = run.Error.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(earlierIssue is null ? 1 : 2, errors.Length);
        if (earlierIssue is not null)
        {
            Assert.StartsWith($"error: {earlierIssue}:", errors[0], StringComparison.Ordinal);
        }
        Assert.StartsWith($"error: --mapping row {row}:", errors[^1], StringComparison.Ordinal);
        Assert.Contains("positive length", errors[^1], StringComparison.Ordinal);
    }

    /// <summary>Rejects Customized Merge requests without explicit mappings.</summary>
    [Fact]
    public async Task GeneralMergePreviewRejectsMissingMapping()
    {
        CliRunResult result = await RunCliAsync([
            "customized-merge",
            "preview",
            "--profile",
            "NT51950",
            "--size",
            "0x10",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Equal(
            $"error: at least one --mapping <source-start+target-start+length=path> value is required for Customized Merge{Environment.NewLine}",
            result.Error);
    }

    /// <summary>Rejects output paths on preview because preview must not commit firmware bytes.</summary>
    [Fact]
    public async Task GeneralMergePreviewRejectsOutputOption()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);

        CliRunResult result = await RunCliAsync([
            "customized-merge",
            "preview",
            "--profile",
            "NT51950",
            "--size",
            "0x10",
            "--mapping",
            $"0x0+0x0+0x1={source}",
            "--output",
            workspace.PathFor("out.bin"),
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("unknown option '--output'", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Reports source bounds violations before running the composition executor.</summary>
    [Fact]
    public async Task GeneralMergePreviewRejectsSourceRangePastInputLength()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft(
                "0x10",
                [Mapping("customized-merge-map-1", source, "0x1", "0x4", "0x3")]),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        CompositionIssue issue = Assert.Single(prepared.Issues);
        Assert.Equal(
            "general.admission.source-out-of-bounds",
            issue.Code);
    }

    /// <summary>Prints Customized Merge issues directly when no report path is requested.</summary>
    [Fact]
    public async Task GeneralMergePreviewPrintsIssuesWhenReportIsNotRequested()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);

        CliRunResult result = await RunCliAsync([
            "customized-merge",
            "preview",
            "--profile",
            "NT51950",
            "--size",
            "0x10",
            "--mapping",
            $"0x1+0x4+0x3={source}",
        ]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Customized Merge failed; no JSON report was written. Issues:", result.Error, StringComparison.Ordinal);
        Assert.Contains(
            "general.admission.source-out-of-bounds",
            result.Error,
            StringComparison.Ordinal);
        Assert.Contains("source [0x1, 0x4) exceeds", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Rejects a blank output length at the canonical Application authoring boundary.</summary>
    [Fact]
    public void GeneralMergeBlankOutputLengthProducesAuthoringIssue()
    {
        bool resolved = new GeneralMergeInitializerInput("").TryResolve(
            out GeneralMergeOutputInitializer? initializer,
            out CompositionIssue? issue);

        Assert.False(resolved);
        Assert.Null(initializer);
        Assert.Equal(GeneralMergeInitializerIssueCodes.CapacityInvalid, issue?.Code);
    }

    /// <summary>Atomically replaces an unrelated existing composition output.</summary>
    [Fact]
    public async Task GeneralMergeBuildReplacesExistingOutputWithoutOverwriteFlag()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12]);
        string output = workspace.Write("out.bin", [0xFE, 0xED]);

        CompositionRunResult result = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft(
                "0x4",
                [Mapping("customized-merge-map-1", source, "0x0", "0x0", "0x2")]),
            build: true,
            TestContext.Current.CancellationToken,
            output);

        Assert.True(result.Succeeded);
        GoldenAssert.AssertEqualsGolden((byte[])[0x10, 0x11, 0xFF, 0xFF], await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>Rejects overlapping Customized Merge targets through Application admission.</summary>
    [Fact]
    public async Task GeneralMergePreviewRejectsOverlappingTargetMappings()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft("0x10", [
                Mapping("customized-merge-map-1", source, "0x0", "0x4", "0x3"),
                Mapping("customized-merge-map-2", source, "0x1", "0x5", "0x2"),
            ]),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        CompositionIssue issue = Assert.Single(prepared.Issues);
        Assert.Equal(
            "general.admission.target-intersection",
            issue.Code);
        Assert.Contains(
            "[0x5, 0x7)",
            issue.Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "customized-merge-map-1",
            issue.Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "customized-merge-map-2",
            issue.Message,
            StringComparison.Ordinal);
    }

    /// <summary>Reordering stable General mapping ids preserves the same overlap blocker.</summary>
    [Fact]
    public async Task GeneralMergeOverlapReportIsIndependentOfRowOrder()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        AuthoringMappingState first = Mapping("stable-a", source, "0x0", "0x4", "0x3");
        AuthoringMappingState second = Mapping("stable-b", source, "0x1", "0x5", "0x2");

        GeneralAuthoringSessionPreparation forward =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft("0x10", [first, second]),
            TestContext.Current.CancellationToken);
        GeneralAuthoringSessionPreparation reverse =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft("0x10", [second, first]),
            TestContext.Current.CancellationToken);

        CompositionIssue forwardIssue = Assert.Single(forward.Issues);
        CompositionIssue reverseIssue = Assert.Single(reverse.Issues);
        Assert.Equal(
            (forwardIssue.Code, forwardIssue.Message, forwardIssue.OperationId, forwardIssue.Severity),
            (reverseIssue.Code, reverseIssue.Message, reverseIssue.OperationId, reverseIssue.Severity));
    }

    /// <summary>Verifies a rejected V2 Customized Merge request does not disable unrelated Standard Merge or Replace workflows.</summary>
    [Fact]
    public async Task GeneralMergeV2RejectionDoesNotDisableUnrelatedWorkflows()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);

        GeneralAuthoringSessionPreparation rejected =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51950",
            GeneralTestDraftFactory.CreateMergeDraft("0x10", [
                Mapping("customized-merge-map-1", source, "0x0", "0x4", "0x3"),
                Mapping("customized-merge-map-2", source, "0x1", "0x5", "0x2"),
            ]),
            TestContext.Current.CancellationToken);

        Assert.False(rejected.Succeeded);

        string dp = workspace.Write("standard-dp.bin", new byte[0x40000]);
        byte[] tpInput = new byte[0x3C000];
        tpInput[0] = 0xA7;
        tpInput[1] = 0x58;
        tpInput[0x17] = 1;
        "\0NVT"u8.CopyTo(tpInput.AsSpan(0xFFC));
        string tp = workspace.Write("standard-tp.bin", tpInput);
        CompositionRunResult standardMerge = await StandardMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            "NT51923",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionAddressSpaceIds.DpInput] = dp,
                [CompositionAddressSpaceIds.TpInput] = tp,
            },
            build: false,
            TestContext.Current.CancellationToken);

        Assert.True(standardMerge.Succeeded);

        ReplaceCliCommandTests.Nt51926SelectiveVnRegression fixture =
            ReplaceCliCommandTests.LoadNt51926SelectiveVnRegression();
        CliRunResult replace = await CliTestHarness.RunAsync(
            [
                "ctrlram-replace",
                "preview",
                "--profile",
                "NT51926",
                "--ic-num",
                "cascade",
                "--base",
                CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact),
                "--ctrlram",
                $"replace-ctrlram-vn={CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact)}",
            ],
            TestContext.Current.CancellationToken);

        Assert.Equal(0, replace.ExitCode);
        Assert.Contains("Status: Succeeded", replace.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// Uses synthetic sources and a hand-authored full-output mapping oracle for every currently
    /// admitted built-in IC; this is not direct firmware Golden evidence.
    /// </summary>
    [Theory]
    [InlineData("NT51917", "nt51917-customized-merge-logical-candidate")]
    [InlineData("NT51919", "nt51919-customized-merge-logical-candidate")]
    [InlineData("NT51929", "nt51929-customized-merge-logical-candidate")]
    [InlineData("NT51932", "nt51932-customized-merge-logical-candidate")]
    [InlineData("NT51923", "nt51923-customized-merge-logical-candidate")]
    [InlineData("NT51926", "nt51926-customized-merge-logical-candidate")]
    [InlineData("NT51927", "nt51927-customized-merge-logical-candidate")]
    [InlineData("NT51928", "nt51928-customized-merge-logical-candidate")]
    [InlineData("NT51950", "nt51950-customized-merge-logical-candidate")]
    [InlineData("NT51951", "nt51951-customized-merge-logical-candidate")]
    public async Task GeneralMergeV2DefaultRouteAppliesDeclaredSyntheticMappings(
        string icId,
        string candidateProfileId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(candidateProfileId);

        using var workspace = TempWorkspace.Create();
        string firstSource = workspace.Write("first.bin", [0x10, 0x11, 0x12, 0x13]);
        string secondSource = workspace.Write("second.bin", [0x20, 0x21, 0x22]);
        AuthoringMappingState[] mappings =
        [
            Mapping("customized-merge-map-1", firstSource, "0x1", "0x0", "0x3"),
            Mapping("customized-merge-map-2", secondSource, "0x0", "0x6", "0x2"),
            Mapping("customized-merge-map-3", firstSource, "0x0", "0x8", "0x1"),
        ];
        string output = workspace.PathFor("output.bin");
        CompositionRunResult result = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(BootstrapTestHost.Canonical,
            icId,
            GeneralTestDraftFactory.CreateMergeDraft("0x10", mappings),
            build: true,
            TestContext.Current.CancellationToken,
            output);

        Assert.True(result.Succeeded);
        Assert.Equal(candidateProfileId, result.ProfileId);
        GoldenAssert.AssertEqualsGolden(
            (byte[])[0x11, 0x12, 0x13, 0xFF, 0xFF, 0xFF, 0x20, 0x21, 0x10, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF],
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));

        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement root = report.RootElement;
        Assert.Equal(candidateProfileId, root.GetProperty("ProfileId").GetString());
        Assert.Equal("customized-merge", root.GetProperty("ExperienceId").GetString());
        Assert.Equal("Merge", root.GetProperty("CompositionKind").GetString());
        Assert.Equal(3, root.GetProperty("Operations").GetArrayLength());
    }

    /// <summary>Verifies the typed default V2 route reports its registered profile identity.</summary>
    [Fact]
    public async Task GeneralMergeV2DefaultRouteReportsRegisteredProfileForCanonicalDraft()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        CompositionRunResult result = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51926",
            GeneralTestDraftFactory.CreateMergeDraft(
                "0x10",
                [Mapping("map-1", source, "0x0", "0x0", "0x1")]),
            build: false,
            TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.Equal("nt51926-customized-merge-logical-candidate", result.ProfileId);
    }

    /// <summary>Verifies the V2 default route rejects an unadmitted member rather than recreating a legacy profile.</summary>
    [Fact]
    public async Task GeneralMergeV2DefaultRouteRejectsUnadmittedMemberWithoutLegacyFallback()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);

        GeneralAuthoringSessionPreparation prepared =
            await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(BootstrapTestHost.Canonical,
            "NT51999",
            GeneralTestDraftFactory.CreateMergeDraft(
                "0x10",
                [Mapping("customized-merge-map-1", source, "0x0", "0x0", "0x1")]),
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Equal(
            "customized-merge.v2-candidate.member-not-admitted",
            Assert.Single(prepared.Issues).Code);

    }

    private static Task<CliRunResult> RunCliAsync(string[] args)
    {
        return CliTestHarness.RunAsync(args, TestContext.Current.CancellationToken);
    }

    private static AuthoringMappingState Mapping(
        string id,
        string path,
        string sourceStart,
        string targetStart,
        string length)
    {
        return GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            id,
            path,
            sourceStart,
            targetStart,
            length,
            acceptedFileStamp: File.Exists(path)
                ? FileStamp.FromBytes(File.ReadAllBytes(path))
                : null);
    }
}
