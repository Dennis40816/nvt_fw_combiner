// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Preserves requested runtime mapping sequences and final processor order.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>Mappings retain sparse caller sequences while either processor form sorts last.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(1000)]
    [InlineData(int.MaxValue)]
    public void RuntimeMappingsKeepRequestedSequencesAndProcessorLast(int? processorSequence)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping first = Mapping("z-first", new ByteRange(0, 2), new ByteRange(start, 2), 200);
        ExplicitMapping second = Mapping("a-second", new ByteRange(2, 2), new ByteRange(start + 2, 2), 100);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        selection = selection with { Plan = selection.Plan with { Steps = [processor with { Sequence = processorSequence }] } };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [first, second])));

        Assert.Equal<int>([second.Sequence, first.Sequence, processorSequence ?? 201],
            compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
        Assert.Equal<string>([second.MappingId, first.MappingId, processor.Id!],
            compiled.Plan.OrderedOperations.Select(static operation => operation.OperationId));
        Assert.Equal(CompositionOperationKind.RunExternalProcessor, compiled.Plan.OrderedOperations[^1].Kind);
        Assert.Contains(first.TargetRange, compiled.Plan.OrderedOperations[^1].DeclaredWriteRanges);
        Assert.Contains(second.TargetRange, compiled.Plan.OrderedOperations[^1].DeclaredWriteRanges);
    }

    /// <summary>The IC compiler reuses V2 refusal at and after the declared processor sequence.</summary>
    [Theory]
    [InlineData(100, 100, false)]
    [InlineData(100, 101, false)]
    [InlineData(100, 100, true)]
    [InlineData(100, 101, true)]
    [InlineData(null, int.MaxValue, true)]
    public void RuntimeMappingAtOrAfterDeclaredProcessorIsRefused(int? processorSequence, int mappingSequence, bool editVersion)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping mapping = Mapping("mapping", new ByteRange(0, 4), new ByteRange(start, 4), mappingSequence);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        selection = selection with { Plan = selection.Plan with { Steps = [processor with { Sequence = processorSequence }] } };
        IcRuleCompileRequest request = Request(selection, [mapping]) with
        {
            FirmwareVersionEdit = editVersion ? new V2RuntimeReferenceReplaceFirmwareVersionEdit(
                new ByteRange(0, 2), new ByteRange(2, 1), 0x27, 0x04, "invalid-output", "mismatch-output") : null,
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidCompilation);

        Assert.Equal(RuntimeReferenceMappingAdmission.RuntimeReferenceProcessorOrderInvalid, error.Subject);
    }

    /// <summary>A primitive appended after sparse mappings remains before the undeclared final processor.</summary>
    [Fact]
    public void RuntimePrimitiveAfterMappingsUsesNextSequenceBeforeProcessor()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping mapping = Mapping("mapping", new ByteRange(0, 4), new ByteRange(start, 4), 100);
        IcRuleCompileRequest request = Request(selection, [mapping]);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcStep fill = new(IcStepKind.Fill, "after-mappings", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
        {
            To = new IcEndpoint.Absolute(CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 1), selection.Plan.Mark),
            Fill = 0xFF,
        };
        selection = selection with { Plan = selection.Plan with { Steps = [fill, processor with { Sequence = null }] } };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal<int>([100, 101, 102], compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
        Assert.Equal<string>([mapping.MappingId, fill.Id!, processor.Id!],
            compiled.Plan.OrderedOperations.Select(static operation => operation.OperationId));
    }

    /// <summary>The default processor follows an earlier primitive even when the last appended mapping has a lower sequence.</summary>
    [Fact]
    public void RuntimeDefaultProcessorFollowsMaximumEarlierSequence()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping mapping = Mapping("mapping", new ByteRange(0, 4), new ByteRange(start, 4), 100);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcStep fill = new(IcStepKind.Fill, "earlier", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
        {
            To = new IcEndpoint.Absolute(CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 1), selection.Plan.Mark),
            Fill = 0xFF,
            Sequence = 300,
        };
        selection = selection with { Plan = selection.Plan with { Pre = [fill], Steps = [processor with { Sequence = null }] } };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [mapping])));

        Assert.Equal<int>([mapping.Sequence, 300, 301], compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
        Assert.Equal(CompositionOperationKind.RunExternalProcessor, compiled.Plan.OrderedOperations[^1].Kind);
    }

    /// <summary>The default processor can follow the largest mapping sequence with a representable successor.</summary>
    [Fact]
    public void RuntimeDefaultProcessorFollowsPenultimateSequence()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping mapping = Mapping("mapping", new ByteRange(0, 4), new ByteRange(start, 4), int.MaxValue - 1);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        selection = selection with { Plan = selection.Plan with { Steps = [processor with { Sequence = null }] } };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [mapping])));

        Assert.Equal<int>([mapping.Sequence, int.MaxValue], compiled.Plan.OrderedOperations.Select(static operation => operation.Sequence));
    }

    /// <summary>V2 refuses an exhausted mapping sequence before IC default-sequence arithmetic.</summary>
    [Fact]
    public void RuntimeExhaustedMappingSequenceFailsV2ProcessorOrderAdmission()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = PreReviewSelection();
        long start = selection.Layout.Regions["normal-ctrlram"].Range.Start;
        ExplicitMapping mapping = Mapping("mapping", new ByteRange(0, 4), new ByteRange(start, 4), int.MaxValue);
        IcStep processor = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        selection = selection with { Plan = selection.Plan with { Steps = [processor with { Sequence = null }] } };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, [mapping])), IcFileErrorCode.InvalidCompilation);

        CompositionIssue issue = Assert.Single(error.CompilationIssues);
        Assert.Equal(RuntimeReferenceMappingAdmission.RuntimeReferenceProcessorOrderInvalid, error.Subject);
        Assert.Equal(error.Subject, issue.Code);
        Assert.Equal("Every runtime reference Replace mapping must run before the profile-owned Legacy Combiner refresh stage.", issue.Message);
        Assert.Equal(processor.Id, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }
}
