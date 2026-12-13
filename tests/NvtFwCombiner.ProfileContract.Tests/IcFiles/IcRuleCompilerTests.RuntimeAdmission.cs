// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Characterizes the first admission boundary before retiring repeated mapping admission.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>The initial admission reports the complete processor-order refusal before later compilation.</summary>
    [Theory]
    [InlineData(100, 100)]
    [InlineData(100, 101)]
    [InlineData(null, int.MaxValue)]
    public void InitialRuntimeAdmissionOwnsCompleteProcessorOrderRefusal(int? processorSequence, int mappingSequence)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        selection = selection with { Plan = selection.Plan with { Steps = [processor with { Sequence = processorSequence }] } };
        ExplicitMapping mapping = Mapping("mapping", new ByteRange(0, 4),
            new ByteRange(selection.Layout.Regions["normal-ctrlram"].Range.Start, 4), mappingSequence);
        IcRuleCompileRequest request = Request(selection, [mapping]);
        V2RuntimeReferenceReplaceCompileRequest admission = new(
            request.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
            request.Mappings);

        IReadOnlyList<CompositionIssue> expected = IcContractProjector.ValidateRuntimeReferenceRequest(selection, admission);
        IcFileError actual = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal(V2CompositionPlanCompiler.RuntimeReferenceProcessorOrderInvalid, Assert.Single(expected).Code);
        Assert.Equivalent(expected, actual.CompilationIssues, strict: true);
    }

    /// <summary>Changing a concrete length after preparation requires fresh direct compiler admission.</summary>
    [Fact]
    public void DirectCompilationRejectsShortenedRuntimeSource()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcRuleCompileRequest seed = Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")]);
        IcRuntimeReferenceInputs prepared = IcFileAssertions.Success(IcRuntimeReferenceInputs.Admit(selection, new(
            seed.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
            seed.Mappings)));
        IcRuleCompileRequest request = new(prepared.Inputs, prepared.Mappings, seed.Processors) { PreparedReference = prepared };
        Assert.True(prepared.Matches(selection, request));
        IcRuleCompileRequest shorter = request with { Inputs = [request.Inputs[0], request.Inputs[1] with { Length = 3 }] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, shorter), IcFileErrorCode.InvalidCompilation);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal("profile.v2.runtime-reference-replace.source-out-of-bounds", issue.Code);
        Assert.Equal("mapping", issue.OperationId);
    }

    /// <summary>A missing contract is refused by the original access projection before repeated mapping admission.</summary>
    [Fact]
    public void MissingRuntimeContractRetainsInitialAccessProjectionRefusal()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        selection = selection with { Contract = null };
        IcRuleCompileRequest request = Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")]);
        IcFileError expected = IcFileAssertions.Failure(IcContractProjector.ProjectAccess(selection), IcFileErrorCode.MissingFact);

        IcFileError actual = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("RegionAccessContract.Requirements", actual.Subject);
        Assert.Equal(expected, actual);
    }

    /// <summary>IC processor declaration validation precedes a missing runtime processor resolution.</summary>
    [Fact]
    public void RuntimeProcessorDeclarationRefusalPrecedesMissingResolution()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        selection = selection with { Plan = selection.Plan with { Steps = [processor with { Reason = string.Empty }] } };
        IcRuleCompileRequest request = Request(selection, [NormalMapping(selection, new ByteRange(0, 4), "mapping")]) with { Processors = [] };
        ArgumentException expected = Assert.Throws<ArgumentException>(() => CompositionOperationDefinition.RunProcessor(
            processor.Id!, processor.Sequence ?? int.MaxValue, processor.Overlap ?? OverlapPolicy.Reject, string.Empty, processor.Run!));

        IcFileError actual = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal(expected.Message, actual.Subject);
        Assert.Empty(actual.CompilationIssues);
    }

    /// <summary>Runtime admission leaves exact and truncated inputs with the existing input geometry owner.</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void RuntimeMappingAdmissionPreservesDeclaredInputNormalization(long actualLength)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        IcInput source = selection.Layout.Inputs["ctrlram-source"] with
        {
            Sizes = [4],
            MinimumLength = null,
            MaximumLength = null,
            TooShort = "reject",
            Padding = null,
            TooLong = "truncate-warning",
        };
        selection = selection with { Layout = selection.Layout with { Inputs = selection.Layout.Inputs.SetItem(source.Id, source) } };
        IcRuleCompileRequest request = Request(selection, [NormalMapping(selection, new ByteRange(0, 2), "mapping")]);
        request = request with { Inputs = [request.Inputs[0], request.Inputs[1] with { Length = actualLength }] };
        AddressSpace expected = IcRuleInputGeometry.CreateRuleInputAddressSpace(source, "source-a", actualLength, selection.Plan.Mark);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        AddressSpace actual = Assert.Single(compiled.Plan.AddressSpaces, static space => space.AddressSpaceId == "source-a");
        Assert.Equivalent(expected, actual, strict: true);
    }
}
