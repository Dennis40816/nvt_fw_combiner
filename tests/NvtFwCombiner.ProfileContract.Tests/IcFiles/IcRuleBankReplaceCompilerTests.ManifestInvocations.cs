// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises AB publication and preservation independently of any native CRC implementation.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>A-only needs no finalizer resolution and preserves the complete different B bank.</summary>
    [Theory]
    [InlineData("NT51950", 1, "nt51950-ab-merge-512k")]
    [InlineData("NT51950", 2, "nt51950-ab-merge-1024k")]
    [InlineData("NT51951", 1, "nt51951-ab-merge-1024k")]
    [InlineData("NT51951", 2, "nt51951-ab-merge-1024k")]
    public async Task PartialAOnlyPreservesBWithoutFinalizerAsync(string ic, int count, string map)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(ic, count, map);
        selection = SelectPartialBanks(catalog, selection, "a");
        request = request with { Banks = [request.Banks[0]], BaseRequest = request.BaseRequest with { Processors = [] } };
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        (CompositionExecutionResult result, _) = await ExecutePartialPlanAsync(compiled, request);

        Assert.DoesNotContain(compiled.Plan.OrderedOperations, static operation => operation.OperationId == "ab-replace/b-finalize");
        AssertPreserved(request.Reference, result, new ByteRange(request.Reference.LengthBytes / 2, request.Reference.LengthBytes / 2));
    }

    /// <summary>B-only preserves all A bytes and finalization changes only the three declared B words.</summary>
    [Theory]
    [InlineData("NT51950", 1, "nt51950-ab-merge-512k")]
    [InlineData("NT51950", 2, "nt51950-ab-merge-1024k")]
    [InlineData("NT51951", 1, "nt51951-ab-merge-1024k")]
    [InlineData("NT51951", 2, "nt51951-ab-merge-1024k")]
    public async Task PartialBOnlyPreservesAAndFinalizesOnlyThreeWordsAsync(string ic, int count, string map)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(ic, count, map);
        selection = SelectPartialBanks(catalog, selection, "b");
        request = request with { Banks = [request.Banks[1]] };
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        (CompositionExecutionResult result, byte[]? beforeFinalizer) = await ExecutePartialPlanAsync(compiled, request);

        long delta = request.Reference.LengthBytes / 2;
        AssertPreserved(request.Reference, result, new ByteRange(0, delta));
        byte[] expected = [.. Assert.IsType<byte[]>(beforeFinalizer)];
        expected.AsSpan(checked((int)delta + 0xA100), 4).Fill(0x5A);
        expected.AsSpan(checked((int)delta + 0xA110), 4).Fill(0x5A);
        expected.AsSpan(checked((int)delta + 0xA130), 4).Fill(0x5A);
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }

    /// <summary>Both selects two local postbuilds and exactly one manifest finalizer with a null payload.</summary>
    [Theory]
    [InlineData("NT51950", 1, "nt51950-ab-merge-512k")]
    [InlineData("NT51950", 2, "nt51950-ab-merge-1024k")]
    [InlineData("NT51951", 1, "nt51951-ab-merge-1024k")]
    [InlineData("NT51951", 2, "nt51951-ab-merge-1024k")]
    public void PartialBothHasOneNullPayloadFinalizer(string ic, int count, string map)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(ic, count, map);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        CompositionOperation finalizer = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.OperationId == "ab-replace/b-finalize");
        Assert.Same(compiled.Plan.OrderedOperations[^1], finalizer);
        Assert.Null(finalizer.ExternalProcessorInvocation!.ProtocolPlan);
        Assert.Equal(2, compiled.Plan.OrderedOperations.Count(static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor && operation.ExternalProcessorInvocation!.ProtocolPlan is not null));
    }

    /// <summary>The smaller cascade local prefix cannot publish either retained bank tail.</summary>
    [Fact]
    public async Task PartialCascadeRetainsBothUnpublishedTailsAsync()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(
            "NT51950", 2, "nt51950-ab-merge-1024k");
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        (CompositionExecutionResult result, _) = await ExecutePartialPlanAsync(compiled, request);

        AssertPreserved(request.Reference, result, new ByteRange(0x40000, 0x40000));
        AssertPreserved(request.Reference, result, new ByteRange(0xC0000, 0x40000));
        Assert.All(compiled.Plan.OrderedOperations.Where(static operation => operation.OperationId.EndsWith("/publish", StringComparison.Ordinal)),
            static operation => Assert.Equal(0x40000, operation.TargetRange.Length));
    }

    /// <summary>A genuine bank-local postbuild cannot consume an AB manifest resolution.</summary>
    [Fact]
    public void LocalPostbuildRejectsManifestResolution()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request) = PartialManifestCase(
            "NT51950", 1, "nt51950-ab-merge-512k");
        IcBankReplaceRequest bank = request.Banks[0];
        IcResolvedManifestInvocation manifest = Assert.IsType<IcResolvedManifestInvocation>(request.BaseRequest.Processors.Values.First().ManifestInvocation);
        request = request with { Banks = [bank with { Processor = bank.Processor with { ManifestInvocation = manifest } }, request.Banks[1]] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("manifest.command-family", error.Subject);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection, IcBankReplaceCompileRequest Request) PartialManifestCase(string ic, int count, string map)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, $"ab-replace@{map}@{count}-ic", count);
        IcBankReplaceCompileRequest request = PartialRequest(catalog, selection, count);
        byte[] bytes = request.Reference.Bytes.ToArray();
        int delta = bytes.Length / 2;
        // Different bank payloads and tails expose accidental cross-bank copying.
        bytes[0x38000] = 0x17;
        bytes[delta + 0x38000] = 0x29;
        bytes[delta - 1] = 0x31;
        bytes[^1] = 0x43;
        request = request with { Reference = new FirmwareArtifactPayload("reference-base", bytes) };
        return (catalog, selection, request);
    }

    private static IcRuleSelection SelectPartialBanks(IcRuleCatalog catalog, IcRuleSelection selection, string banks)
    {
        return IcFileAssertions.Success(IcRuleSelector.Select(catalog, selection.Ic.IcIds[0], selection.Binding.Id,
            selection.Facts.SetItem("setting.banks", IcFactValue.String(banks))));
    }

    private static async Task<(CompositionExecutionResult Result, byte[]? BeforeFinalizer)> ExecutePartialPlanAsync(
        IcCompiledRulePlan compiled, IcBankReplaceCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = compiled.CapturedReferences.ToDictionary(
            static reference => reference.ArtifactId, static reference => reference.Bytes.ToArray(), StringComparer.Ordinal);
        inputs.Add("source", [0x12, 0x34]);
        // Per-execution capture, written by the engine's sequential processor callback.
        byte[]? beforeFinalizer = null;
        CompositionExecutionResult result = await CompositionEngine.ExecuteAsync(compiled.Plan, new CompositionExecutionInput(inputs),
            (operation, bytes, _, _, _) =>
            {
                byte[] output = bytes.ToArray();
                if (operation.OperationId == "ab-replace/b-finalize")
                {
                    beforeFinalizer = bytes.ToArray();
                    foreach (ByteRange range in operation.DeclaredWriteRanges)
                    {
                        output.AsSpan(checked((int)range.Start), checked((int)range.Length)).Fill(0x5A);
                    }
                }

                // A deterministic processor seam tests publication only. This is
                // not native execution, CRC evidence or an expected Golden output.
                return ValueTask.FromResult(CompositionExternalProcessorResult.Success(output));
            }, TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(request.Reference.LengthBytes, result.OutputBytes.Length);
        return (result, beforeFinalizer);
    }

    private static void AssertPreserved(FirmwareArtifactPayload reference, CompositionExecutionResult result, ByteRange range)
    {
        Assert.True(reference.Bytes.Slice(checked((int)range.Start), checked((int)range.Length))
            .SequenceEqual(result.OutputBytes.Span.Slice(checked((int)range.Start), checked((int)range.Length))));
    }
}
