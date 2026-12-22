// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Admits the complete source set for every selected bank without bypassing local geometry.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>Two or three captured sources reach both local plans with independent bindings.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void MultipleSourcesCompileForBothBanks(int sourceCount)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, sourceCount);
        request = request with
        {
            Banks = [request.Banks[0], request.Banks[1] with { TpSources = [.. request.Banks[1].TpSources.Reverse()] }],
        };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(request.Banks[0].TpSources.Select(static source => source.BindingId).Order(StringComparer.Ordinal),
            compiled.Plan.OrderedOperations.Where(static operation => operation.SourceSpaceId is { } source &&
                source.StartsWith("source-", StringComparison.Ordinal)).Select(static operation => operation.SourceSpaceId)
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.Equal(2 * sourceCount, compiled.Plan.OrderedOperations.Count(static operation =>
            operation.Kind == CompositionOperationKind.ReplaceRange));
    }

    /// <summary>A repeated binding cannot count as two sources even when the base input is unique.</summary>
    [Fact]
    public void DuplicateSourceBindingFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 2);
        IcBankReplaceRequest bank = request.Banks[0];
        request = request with { Banks = [bank with { TpSources = [.. bank.TpSources, bank.TpSources[0]] }, request.Banks[1]] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal("profile.v2.runtime-reference-replace.binding-invalid", error.Subject);
        Assert.Equal(error.Subject, issue.Code);
        Assert.Equal("Runtime reference-replace bindings must be unique declared reference or source instances with valid exact lengths.", issue.Message);
        Assert.Null(issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>Every supplied source must participate in each bank's mappings.</summary>
    [Fact]
    public void UnusedSourceFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 3);
        IcBankReplaceRequest bank = request.Banks[0];
        request = request with { Banks = [bank with { Mappings = [.. bank.Mappings.Take(2)] }, request.Banks[1]] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>A mapping cannot read a binding that is absent from the bank's source set.</summary>
    [Fact]
    public void MappingToUnknownSourceFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 2);
        IcBankReplaceRequest bank = request.Banks[0];
        ExplicitMapping mapping = SourceMapping("unknown", 3, bank.Mappings[0].TargetRange.Start + 4);
        request = request with { Banks = [bank with { Mappings = [.. bank.Mappings, mapping] }, request.Banks[1]] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>The outer request must contain every complete source binding, including its length.</summary>
    [Fact]
    public void SourceMissingFromBaseRequestFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 2);
        request = request with { BaseRequest = request.BaseRequest with { Inputs = [request.ReferenceBinding, request.Banks[0].TpSources[0]] } };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>Two individually valid bank sets cannot select different sources in one run.</summary>
    [Fact]
    public void DifferentSourceSetsPerBankFailClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 3);
        request = request with
        {
            Banks = [request.Banks[0] with
            {
                TpSources = [.. request.Banks[0].TpSources.Take(2)],
                Mappings = [.. request.Banks[0].Mappings.Take(2)],
            }, request.Banks[1] with
            {
                TpSources = [.. request.Banks[1].TpSources.Skip(1)],
                Mappings = [.. request.Banks[1].Mappings.Skip(1)],
            }],
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("selected banks must share source bindings", error.Subject);
    }

    /// <summary>An empty bank source array never admits a reference-only Replace request.</summary>
    [Fact]
    public void EmptyBankSourcesFailClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        request = request with { Banks = [request.Banks[0] with { TpSources = [] }, request.Banks[1]] };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>A source assigned to another slot cannot bypass CtrlRAM input admission.</summary>
    [Fact]
    public void SourceOnDifferentSlotFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 2);
        IcResolvedInput changed = request.Banks[0].TpSources[1] with { SlotId = "source" };
        request = ReplaceSecondSource(request, changed);

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>The base may not hide an extra input outside the admitted source set.</summary>
    [Fact]
    public void ExtraBaseInputFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 2);
        request = request with
        {
            BaseRequest = request.BaseRequest with { Inputs = [.. request.BaseRequest.Inputs, new IcResolvedInput("extra", "ctrlram-source", 2)] },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);
    }

    /// <summary>Each additional source retains the local positive length and source range checks.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2147483648L)]
    public void InvalidAdditionalSourceLengthFailsClosed(long length)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = MultipleSourceRequest(catalog, selection, 2);
        request = ReplaceSecondSource(request, request.Banks[0].TpSources[1] with { Length = length });

        _ = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, selection, request));
    }

    private static IcBankReplaceCompileRequest ReplaceSecondSource(IcBankReplaceCompileRequest request, IcResolvedInput changed)
    {
        ImmutableArray<IcResolvedInput> sources = [request.Banks[0].TpSources[0], changed];
        return request with
        {
            BaseRequest = request.BaseRequest with { Inputs = [request.ReferenceBinding, .. sources] },
            Banks = [.. request.Banks.Select(bank => bank with { TpSources = sources })],
        };
    }

    private static IcBankReplaceCompileRequest MultipleSourceRequest(IcRuleCatalog catalog, IcRuleSelection selection, int count)
    {
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        long target = request.Banks[0].Mappings[0].TargetRange.Start;
        ImmutableArray<IcResolvedInput> sources = [.. Enumerable.Range(1, count).Select(static index =>
            new IcResolvedInput($"source-{index}", "ctrlram-source", 2))];
        ImmutableArray<ExplicitMapping> mappings = [.. sources.Select((source, index) => SourceMapping(source.BindingId, index + 1, target + (2 * index)))];
        return request with
        {
            BaseRequest = request.BaseRequest with { Inputs = [request.ReferenceBinding, .. sources] },
            Banks = [.. request.Banks.Select(bank => bank with { TpSources = sources, Mappings = mappings })],
        };
    }

    private static ExplicitMapping SourceMapping(string binding, int sequence, long target)
    {
        return new ExplicitMapping($"replace-source-{sequence}", sequence, ExplicitMappingOperationKind.ReplaceRange,
            binding, new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(target, 2), OverlapPolicy.Reject, 1, "Synthetic bank source admission mapping.");
    }
}
