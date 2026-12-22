// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Uses the existing engine, staged processor host and approved full-output difference contracts.</summary>
public sealed partial class IcRuleGoldenExecutionTests
{
    /// <summary>Compares the complete manual CtrlRAM TP build followed by Standard Merge with its certified owner output.</summary>
    [Theory(Skip = "Requires the packaged Windows legacy Combiner processor.", SkipUnless = nameof(IsWindows))]
    [InlineData("nt51927-fw141-single-auto-prj-529-20260717")]
    [InlineData("nt51950-fw200-single-auto-prj-676-20260717")]
    [InlineData("nt51951-fw200-single-auto-prj-695-20260718")]
    public async Task ManualCtrlRamTpBuildThenStandardMergeMatchesCompleteGoldenAsync(string caseId)
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace, caseId);
        string ic = goldenCase.GetProperty("ic").GetString()!;
        using TempWorkspace workspace = TempWorkspace.Create("nfc-manual-two-step-golden");
        Dictionary<string, string> replacements = ReplacementPaths(goldenCase);
        replacements.Add(CompositionSlotIds.ReplaceBase, ArtifactPath(goldenCase, "tp-input"));
        string tpOutput = workspace.PathFor("replaced-tp.bin");

        CompositionRunResult replaced = await CtrlRamReplaceTestSupport.RunAsync(
            BootstrapTestHost.Canonical, ic, "single", ExperienceIds.CtrlRamReplace,
            replacements, true, TestContext.Current.CancellationToken, tpOutput);

        Assert.True(replaced.Succeeded, IssueCodes(replaced.Report.Issues));
        Assert.Equal(tpOutput, replaced.CommittedOutputId);
        Assert.Equal(CanonicalGoldenTestData.Artifact(goldenCase, "tp-input").GetProperty("size").GetInt64(),
            new FileInfo(tpOutput).Length);
        string mergedOutput = workspace.PathFor("merged-output.bin");
        Dictionary<string, string> mergeInputs = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpInput] = ArtifactPath(goldenCase, "dp-input"),
            [CompositionAddressSpaceIds.TpInput] = tpOutput,
        };

        CompositionRunResult merged = await StandardMergeTestSupport.RunAsync(
            BootstrapTestHost.Services, ic, mergeInputs, true,
            TestContext.Current.CancellationToken, mergedOutput);

        Assert.True(merged.Succeeded, IssueCodes(merged.Report.Issues));
        Assert.Equal(mergedOutput, merged.CommittedOutputId);
        AssertGoldenContract(goldenCase, null,
            StandardMergeTestSupport.PreviousBlankFill(ic, ReadPath(mergedOutput)));
        output.WriteLine($"manual-two-step | {ic} | {caseId} | complete-output | sha256={merged.OutputSha256}");
    }

    /// <summary>Complete comparison rejects a change at either end without printing the differing bytes.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void CompleteComparisonRejectsChangesAtEitherEnd(int offset)
    {
        byte[] expected = [0x11, 0x22, 0x33];
        byte[] actual = [.. expected];
        actual[offset] ^= 0xFF;

        Xunit.Sdk.XunitException error = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertSameBytes(expected, actual));

        Assert.Contains($"output-image offset=0x{offset:X}, length=0x1", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A matching prefix cannot hide a missing final byte.</summary>
    [Fact]
    public void CompleteComparisonRejectsMissingTail()
    {
        byte[] expected = [0x11, 0x22, 0x33];
        byte[] actual = [0x11, 0x22];

        Xunit.Sdk.XunitException error = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertSameBytes(expected, actual));

        Assert.Contains("output-image offset=0x2, length=0x1", error.Message, StringComparison.Ordinal);
    }

    private static Task<CompositionExecutionResult> ExecutePlanAsync(
        CompositionPlan plan, Dictionary<string, byte[]> inputs, JsonElement goldenCase, string runId)
    {
        int? count = goldenCase.TryGetProperty("icCount", out JsonElement declaredCount)
            ? declaredCount.GetInt32() : null;
        return ExecutePlanAsync(plan, new CompositionExecutionInput(inputs), count, runId);
    }

    internal static async Task<CompositionExecutionResult> ExecutePlanAsync(
        CompositionPlan plan, CompositionExecutionInput input, int? count, string runId)
    {
        if (!plan.OrderedOperations.Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor))
        {
            return CompositionEngine.Execute(plan, input);
        }

        ExternalProcessorEnvironmentLease lease = ExternalProcessorEnvironmentTestSupport.AcquireCurrent();
        IExternalProcessor processor = Assert.IsType<IExternalProcessor>(lease.Processor, exactMatch: false);
        return await CompositionEngine.ExecuteAsync(plan, input,
            async (operation, bytes, stagedSources, stagedArtifacts, cancellationToken) =>
            {
                Assert.True(ExternalProcessorEnvironmentTestSupport.IsCurrent(lease.Generation));
                ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(operation.ExternalProcessorInvocation);
                ExternalProcessorResult result = await processor.TransformAsync(new ExternalProcessorRequest(
                    runId, invocation.ProcessorId, invocation.ToolBindingId, bytes,
                    invocation.AllowedWriteRanges, stagedSources: stagedSources, stagedArtifacts: stagedArtifacts,
                    resolvedIcCount: count, protocolPlan: invocation.ProtocolPlan), cancellationToken);
                Assert.NotEmpty(result.ExecutedCommands);
                AssertManifestExecutedCommand(invocation, result);
                return result.Succeeded ? CompositionExternalProcessorResult.Success(result.OutputBytes)
                    : CompositionExternalProcessorResult.Failed(result.Issues);
            }, TestContext.Current.CancellationToken);
    }

    private static void AssertGoldenContract(JsonElement goldenCase, JsonElement? expectedView, ReadOnlySpan<byte> actual)
    {
        JsonElement expectedArtifact = Assert.Single(goldenCase.GetProperty("artifacts").EnumerateArray(),
            static artifact => artifact.GetProperty("role").GetString() == "expected");
        byte[] completeExpected = ReadArtifact(goldenCase, expectedArtifact.GetProperty("artifactId").GetString()!);
        if (expectedView is { } view)
        {
            Assert.Equal(expectedArtifact.GetProperty("artifactId").GetString(), view.GetProperty("artifactId").GetString());
            int start = view.GetProperty("start").GetInt32();
            int length = view.GetProperty("length").GetInt32();
            ReadOnlySpan<byte> expected = completeExpected.AsSpan(start, length);
            Assert.Equal(view.GetProperty("sha256").GetString(), Hash(expected));
            Assert.Equal(0, start);
            // Project only the already-certified route expectedView. The existing full-output
            // comparator then checks the complete declared TP output, never a padded candidate.
            JsonObject projection = Assert.IsType<JsonObject>(JsonNode.Parse(goldenCase.GetRawText()));
            JsonArray artifacts = Assert.IsType<JsonArray>(projection["artifacts"]);
            JsonNode projectedExpected = Assert.IsType<JsonNode>(Assert.Single(artifacts,
                static artifact => artifact?["role"]?.GetValue<string>() == "expected"), exactMatch: false);
            projectedExpected["size"] = length;
            projectedExpected["sha256"] = view.GetProperty("sha256").GetString();
            using JsonDocument contract = JsonDocument.Parse(projection.ToJsonString());
            _ = CanonicalGoldenTestData.AssertAllowedByteDifferences(contract.RootElement, expected, actual);
            return;
        }

        CanonicalGoldenTestDisposition disposition = CanonicalGoldenTestData.TestDisposition(goldenCase);
        if (disposition.Kind == CanonicalGoldenTestDispositionKind.DirectFullOutput)
        {
            AssertSameBytes(completeExpected, actual);
            return;
        }

        CanonicalGoldenDifferenceResult differences =
            CanonicalGoldenTestData.AssertAllowedByteDifferences(goldenCase, completeExpected, actual);
        string property = goldenCase.GetProperty("testDisposition").GetProperty("differenceContractProperty").GetString()!;
        JsonElement bounds = goldenCase.GetProperty(property);
        if (bounds.TryGetProperty("differenceCounts", out JsonElement counts) &&
            counts.TryGetProperty("ownerToV2", out JsonElement exactCount))
        {
            Assert.Equal(exactCount.GetInt64(), differences.DifferenceCount);
        }
        if (bounds.TryGetProperty("v2OutputSha256", out JsonElement actualHash))
        {
            Assert.True(StringComparer.Ordinal.Equals(actualHash.GetString(), Hash(actual)),
                DifferenceSummary(completeExpected, actual));
        }
    }

    private static void AssertSameBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        Assert.True(expected.SequenceEqual(actual), DifferenceSummary(expected, actual));
        Assert.True(StringComparer.Ordinal.Equals(Hash(expected), Hash(actual)), DifferenceSummary(expected, actual));
    }

    private static string DifferenceSummary(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        int commonLength = Math.Min(expected.Length, actual.Length);
        int offset = 0;
        while (offset < commonLength && expected[offset] == actual[offset])
        {
            offset++;
        }
        int end = offset;
        while (end < commonLength && expected[end] != actual[end])
        {
            end++;
        }

        int length = offset == commonLength ? Math.Abs(expected.Length - actual.Length) : end - offset;
        return $"output-image offset=0x{offset:X}, length=0x{length:X}";
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}
