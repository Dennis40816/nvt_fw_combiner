// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Admits located source declarations and lowers them through existing Domain contracts.</summary>
public sealed class IcSourceContractTests
{
    /// <summary>The template declaration retains canonical expected lengths and warning identity.</summary>
    [Fact]
    public void LoaderRetainsTypedEnvelopeAndSourceChecks()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcSourceEnvelope envelope = Assert.IsType<IcSourceEnvelope>(
            catalog.Ics["ic/nt51950.yaml"].Layouts["nt51950-standard-merge-256k"].SourceEnvelope);

        Assert.Equal("nt51950-standard-merge-256k", envelope.Binding.LayoutTemplateMapId);
        Assert.Equal<long>([0x40000, 0x80000, 0x100000], envelope.Binding.ExpectedOuterLengths);
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", envelope.Binding.UnexpectedLengthIssueCode);
        Assert.False(envelope.Reference);
    }

    /// <summary>Missing, mistyped, out-of-range and unknown values produce located loader failures.</summary>
    [Theory]
    [InlineData("      template-map: \"nt51950-ab-merge-1024k\"\n", "", "MissingField")]
    [InlineData("      kind: \"merge\"", "      kind: true", "InvalidField")]
    [InlineData("      expected-lengths: [\"0x100000\"]", "      expected-lengths: [\"0x0\"]", "InvalidField")]
    [InlineData("      warning-code: \"DP_NONSTANDARD_SIZE_WARNING\"", "      warning-code: \"UNKNOWN\"", "InvalidField")]
    [InlineData("        minimum-length: \"0x1400\"", "        minimum-length: \"0x1\"", "InvalidField")]
    [InlineData("        uniform-issue-code: \"ctrlram.diffdlm.placeholder\"", "        uniform-issue-code: \"UNKNOWN\"", "InvalidField")]
    [InlineData("        minimum-length: \"0x1400\"\n", "", "MissingField")]
    [InlineData("        minimum-length: \"0x1400\"", "        minimum-length: true", "InvalidField")]
    public void InvalidSourceDeclarationReturnsLocatedError(string before, string after, string expectedCode)
    {
        ArgumentNullException.ThrowIfNull(before);
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51950.yaml", before, after);

        IcFileError error = Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(IcFileTreeLoader.Load(sources)).Error;

        Assert.Equal(expectedCode, error.Code.ToString());
        Assert.Equal("ic/nt51950.yaml", error.SourcePath);
        Assert.True(error.Mark.Line > 1);
    }

    /// <summary>Nonstandard input retains its entire exact source and the canonical advisory contract.</summary>
    [Theory]
    [InlineData(0x37000)]
    [InlineData(0x3FFFF)]
    [InlineData(0x40001)]
    public void NonstandardEnvelopeUsesActualSourceExtent(int length)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = StandardSelection();

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            StandardRequest(length)));
        IcStep rootCopy = selection.Plan.Steps[0] with
        {
            From = new IcEndpoint.Region("dp-input", selection.Plan.Initial.Root!, 0, null, selection.Plan.Mark),
            To = new IcEndpoint.Region("output-image", selection.Plan.Initial.Root!, 0, null, selection.Plan.Mark),
        };
        IcCompiledRulePlan original = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog,
            selection with { Plan = selection.Plan with { Steps = [rootCopy, .. selection.Plan.Steps.Skip(2)] } },
            StandardRequest(length)));

        CompositionOperation originalCopy = Assert.Single(original.Plan.OrderedOperations,
            static operation => operation.SourceSpaceId == "dp-input");
        CompositionOperation[] leaves = [.. compiled.Plan.OrderedOperations.Where(static operation => operation.SourceSpaceId == "dp-input")];
        Assert.Equal(new ByteRange(0, length), originalCopy.SourceRange);
        Assert.Equal(originalCopy.SourceRange, originalCopy.TargetRange);
        Assert.Equal<ByteRange>(length == 0x37000
            ? [new ByteRange(0, 0xA000)]
            : [new ByteRange(0, 0xA000), new ByteRange(0x37000, length - 0x37000)],
            leaves.Select(static operation => operation.TargetRange));
        Assert.All(leaves, static operation => Assert.Equal(operation.SourceRange, operation.TargetRange));

        AddressSpace source = Assert.Single(compiled.Plan.AddressSpaces, static space => space.AddressSpaceId == "dp-input");
        Assert.Equal(length, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(length, source.Length);
        Assert.Equal<long>([length], source.AllowedInputLengths);
        Assert.Equal<long>([0x40000, 0x80000, 0x100000], source.ExpectedInputLengths);
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", source.UnexpectedInputLengthIssueCode);
    }

    /// <summary>An equal-length TP retains the captured DP extent without an extra envelope.</summary>
    [Fact]
    public void EqualTpRetainsDpExtent()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = StandardSelection();

        IcRuleCompileRequest request = StandardRequest(0x40000);
        request = request with { Inputs = request.Inputs.SetItem(1, request.Inputs[1] with { Length = 0x40000 }) };
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(0x40000, compiled.Plan.OutputInitialization.Capacity);
        Assert.Null(compiled.SourceEnvelope);
    }

    /// <summary>The complete active stride is required even when every writable DLM byte is present.</summary>
    [Fact]
    public void SourceMissingOnlyProtectedTailStillFailsMinimumLength()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = DiffSelection();

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            DiffRequest(selection, 0x13FF)), IcFileErrorCode.InvalidField);

        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, error.Subject);
    }

    /// <summary>The uniform obligation is produced by IC data and survives a host admission check.</summary>
    [Fact]
    public void SourceChecksLowerToDomainInputLoadValidation()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = DiffSelection();

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            DiffRequest(selection, 0x1400)));

        CompiledUniformInputRangeValidation uniform = Assert.Single(compiled.Validations.OfType<CompiledUniformInputRangeValidation>());
        Assert.Equal("source", uniform.AddressSpaceId);
        Assert.Equal<ByteRange>([new ByteRange(0, 0xB90)], uniform.Ranges);
        Assert.Equal("ctrlram.diffdlm.placeholder", uniform.IssueCode);
        Assert.Equal(CompiledValidationSeverity.Error, uniform.Severity);
    }

    /// <summary>Removing the declaration cannot silently inherit the host's source validation.</summary>
    [Fact]
    public void MissingIcCheckCannotFallBackToHostPolicy()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = DiffSelection();
        IcRuleCompileRequest request = DiffRequest(selection, 0x1400);
        selection = selection with { Layout = selection.Layout with { SourceChecks = [] } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("source-checks.host-policy-mismatch", error.Subject);
    }

    /// <summary>Reference envelopes retain the product's advisory metadata while cloning the complete source.</summary>
    [Theory]
    [InlineData(0x40001)]
    [InlineData(0x80000)]
    public void ReferenceEnvelopeRetainsAdvisoryAndCompleteClone(int length)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51950",
            "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-full-flash", 2);
        ByteRange authority = new(0x36000, 0x780);
        V2RuntimeReferenceReplacePostbuildPolicy policy = new("synthetic-placement", null, null, null,
            authority, authority, authority.Start, authority.Length, "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");
        ExplicitMapping mapping = new("map-normal", 0, ExplicitMappingOperationKind.ReplaceRange, "source",
            new ByteRange(0, 2), "output-image", new ByteRange(selection.Layout.Regions["normal-ctrlram"].Range.Start, 2),
            OverlapPolicy.Reject, 1, "Synthetic normal prefix");
        IcRuleCompileRequest request = new([new IcResolvedInput("reference", "reference-base", length),
            new IcResolvedInput("source", "ctrlram-source", 2)], [mapping],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(selection.Plan.Steps[0].Run!, IcRuleBankTestSupport.Processor(policy)));

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        SourceEnvelopeExtent envelope = Assert.IsType<SourceEnvelopeExtent>(compiled.SourceEnvelope);
        Assert.Equal(length, envelope.ActualOutputLength);
        Assert.Equal(0x40000, envelope.LayoutTemplateCapacity);
        Assert.Equal<long>([0x40000, 0x80000, 0x100000], envelope.ExpectedOuterLengths);
        Assert.Equal("DP_NONSTANDARD_SIZE_WARNING", envelope.UnexpectedLengthIssueCode);
        Assert.Equal(length, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(ImageInitializationKind.Reference, compiled.Plan.OutputInitialization.Kind);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) StandardSelection()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51950",
            "nt51950-standard-merge-dp-perspective@nt51950-standard-merge-256k",
            new Dictionary<string, IcFactValue> { ["dp-input"] = IcFactValue.Boolean(true), ["tp-input"] = IcFactValue.Boolean(true) }));
        return (catalog, selection);
    }

    private static IcRuleCompileRequest StandardRequest(long length)
    {
        return new IcRuleCompileRequest([new IcResolvedInput("dp-input", "dp-input", length),
            new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection) DiffSelection()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        return (catalog, IcRuleBankTestSupport.Select(catalog, "NT51929",
            "nt51929-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", 2));
    }

    private static IcRuleCompileRequest DiffRequest(IcRuleSelection selection, long length)
    {
        ByteRange authority = new(0x2F000, 0x8000);
        V2RuntimeReferenceReplacePostbuildPolicy policy = new("synthetic-placement", "source", [new ByteRange(0, 0xB90)],
            "ctrlram.diffdlm.placeholder", authority, authority, 0x2F000, 0x1000,
            "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");
        ExplicitMapping mapping = new("map-diff", 0, ExplicitMappingOperationKind.ReplaceRange,
            "source", new ByteRange(0, 0xB90), "output-image", new ByteRange(0x2D100, 0xB90),
            OverlapPolicy.Reject, 1, "Synthetic active DLM record");
        return new IcRuleCompileRequest([new IcResolvedInput("reference", "reference-base", 0x40000),
            new IcResolvedInput("source", "ctrlram-source", length)], [mapping],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(selection.Plan.Steps[0].Run!, IcRuleBankTestSupport.Processor(policy)));
    }
}
