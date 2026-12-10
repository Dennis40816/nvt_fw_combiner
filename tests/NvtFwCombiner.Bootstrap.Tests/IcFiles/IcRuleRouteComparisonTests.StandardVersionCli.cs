// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the real IC CLI version build with the independent V2 public host.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>CLI version pairs retain complete V2 bytes, write ranges, backup version and automatic name.</summary>
        [Theory]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x40000)]
        [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718", 0x3C000)]
        [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717", 0x40000)]
        public async Task StandardVersionCliBuildMatchesV2Host(string ic, string caseId, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(caseId);
            using TempWorkspace workspace = TempWorkspace.Create("standard-version-cli-parity");
            Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, length);
            Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
            CompositionHostServices v2 = await Comparison.CtrlRamHostAsync(false);
            CtrlRamFirmwareVersionDraftState draft = new(0x27, 0x04);
            ActiveSessionSnapshot session = PrepareCtrlRamHost(v2, ic, "single", paths, inputs, draft);
            CompositionRunResult expected = await ExecuteCtrlRamHostAsync(v2, session, ic, "single", paths, false,
                workspace.PathFor("preview.bin"));
            Assert.Equal(CompositionExecutionStatus.Succeeded, expected.Status);
            CliGoldenByteEvidence.BuildEvidence actual = await CliGoldenByteEvidence.BuildAsync(workspace, "cli",
                [ExperienceIds.CtrlRamReplace, "build", .. CtrlRamVersionCliInputs(ic, "single", paths),
                    "--firmware-version", "27", "--firmware-sub-version", "04"], automaticName: true);

            Assert.Equal(expected.OutputBytes.ToArray(), actual.Bytes);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(actual.Bytes, CtrlRamV2RouteRegistry.ResolveBaseNvtEndFlag(ic),
                out FirmwareConfigMetadata backup, out int markers));
            Assert.Equal(1, markers);
            Assert.True(backup.IsFirmwareVersionBarValid);
            Assert.Equal(draft.FirmwareVersion, backup.FirmwareVersion);
            Assert.Equal(draft.FirmwareSubVersion, backup.FirmwareSubVersion);
            AssertStandardVersionReportFacts(expected, actual.Report);
            JsonElement outputNaming = actual.Report.GetProperty("OutputNaming");
            DateTimeOffset instant = outputNaming.ValueKind == JsonValueKind.Null
                ? actual.Report.GetProperty("StartedAtUtc").GetDateTimeOffset()
                : outputNaming.GetProperty("ResolvedAtUtc").GetDateTimeOffset();
            CompositionOutputNamePreview naming = AcceptedSessionOutputNameResolver.Resolve(session,
                Assert.IsType<ResolvedCapability>(session.ExactCapability), instant).OutputName;
            Assert.Equal(naming.FileName, actual.Report.GetProperty("Output").GetProperty("FileName").GetString());
        }

        /// <summary>The IC CLI preserves illegal, incomplete and preview-only option refusals before writing output.</summary>
        [Theory]
        [InlineData("build", "--firmware-version", "GG", "--firmware-sub-version", "00")]
        [InlineData("build", "--firmware-version", "100", "--firmware-sub-version", "00")]
        [InlineData("build", "--firmware-sub-version", "04", "--firmware-version", "-1")]
        [InlineData("build", "--firmware-sub-version", "04", null, null)]
        [InlineData("build", "--firmware-version", "27", null, null)]
        [InlineData("preview", "--firmware-version", "27", "--firmware-sub-version", "04")]
        public async Task StandardVersionCliRetainsOptionRefusals(string action, string option, string value, string? secondOption, string? secondValue)
        {
            ArgumentNullException.ThrowIfNull(action);
            ArgumentNullException.ThrowIfNull(option);
            ArgumentNullException.ThrowIfNull(value);
            using TempWorkspace workspace = TempWorkspace.Create("standard-version-cli-refusal");
            string destination = workspace.PathFor("refused.bin");
            string[] pair = secondOption is null ? [] : [secondOption, secondValue!];

            CliRunResult actual = await CliTestHarness.RunAsync([ExperienceIds.CtrlRamReplace, action,
                "--profile", "NT51929", "--ic-num", "single", "--base", workspace.PathFor("absent.bin"),
                "--output", destination, option, value, .. pair], TestContext.Current.CancellationToken);

            Assert.Equal(64, actual.ExitCode);
            Assert.Contains(action == "preview" ? "available only for ctrlram-replace build" :
                secondOption is null ? "must be supplied together" : "require two hexadecimal digits", actual.Error, StringComparison.Ordinal);
            Assert.False(File.Exists(destination));
        }
    }

    private static void AssertStandardVersionReportFacts(CompositionRunResult expectedRun, JsonElement actual)
    {
        using JsonDocument report = JsonDocument.Parse(CompositionRunReportJson.Serialize(expectedRun));
        JsonElement expected = report.RootElement;
        string[] facts = ["Inputs", "Validations", "OutputDifferences", "ImageInitialization", "MapId", "SourceEnvelope", "Issues",
            "IcId", "ModeId", "ExperienceId", "CompositionKind"];
        foreach (string fact in facts)
        {
            Assert.Equal(expected.TryGetProperty(fact, out JsonElement left), actual.TryGetProperty(fact, out JsonElement right));
            if (left.ValueKind != JsonValueKind.Undefined)
            {
                Assert.True(JsonElement.DeepEquals(left, right), fact);
            }
        }
        string[] operationFacts = ["OperationId", "Sequence", "Kind", "Status", "SourceSpaceId", "SourceRange",
            "TargetSpaceId", "TargetRange", "OverlapPolicy", "ProcessorId", "ToolBindingId",
            "ProcessorAllowedReadRanges", "ProcessorAllowedWriteRanges"];
        AssertStandardVersionReportRows(expected, actual, "Operations", operationFacts);
        string[] mutationFacts = ["OperationId", "Kind", "TargetSpaceId", "TargetRange", "ChangedByteCount", "BeforeSha256", "AfterSha256"];
        AssertStandardVersionReportRows(expected, actual, "Mutations", mutationFacts);
    }

    private static void AssertStandardVersionReportRows(JsonElement expected, JsonElement actual, string collection, string[] facts)
    {
        JsonElement[] expectedRows = [.. expected.GetProperty(collection).EnumerateArray()];
        JsonElement[] actualRows = [.. actual.GetProperty(collection).EnumerateArray()];
        Assert.Equal(expectedRows.Length, actualRows.Length);
        for (int index = 0; index < expectedRows.Length; index++)
        {
            foreach (string fact in facts)
            {
                Assert.True(JsonElement.DeepEquals(expectedRows[index].GetProperty(fact), actualRows[index].GetProperty(fact)),
                    $"{collection}[{index}].{fact}");
            }
        }
    }
}
