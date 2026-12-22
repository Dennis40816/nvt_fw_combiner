// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains typed runtime reference overlap ordering through the IC compiler.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs reference safety cases through the shared fixture.</summary>
    public sealed partial class Group08
    {
        /// <summary>Overlapping runtime mappings fail before resolving the requested processor.</summary>
        [Fact]
        public void RuntimeReferenceMappingOverlapPrecedesMissingProcessor()
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            (_, IcRuleSelection selection, IcRuleCompileRequest seed) =
                PinnedReferenceRequest(source, Comparison.PinnedReferenceIdentity());
            ExplicitMapping first = Assert.Single(seed.Mappings);
            ExplicitMapping second = new("second", first.Sequence + 1, first.OperationKind, first.SourceBindingId,
                first.SourceRange, first.TargetSpaceId, first.TargetRange, first.OverlapPolicy, first.Alignment, first.Reason);
            IcRuleCompileRequest request = seed with { Mappings = [first, second], Processors = seed.Processors.Clear() };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(source.Catalog.Require(), selection, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            CompositionIssue issue = Assert.Single(error.CompilationIssues);
            Assert.Equal("profile.v2.plan.operation-overlap", issue.Code);
            Assert.Equal(second.MappingId, issue.OperationId);
        }

        /// <summary>A post step must still be checked against writes admitted before the processor.</summary>
        [Fact]
        public void RuntimeReferencePostStepCannotOverlapAnAdmittedMapping()
        {
            IcBuiltInFirmwareSource source = Comparison.Products.DynamicSource;
            (_, IcRuleSelection selection, IcRuleCompileRequest request) =
                PinnedReferenceRequest(source, Comparison.PinnedReferenceIdentity());
            ExplicitMapping mapping = Assert.Single(request.Mappings);
            IcStep fill = new(IcStepKind.Fill, "post-fill", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
            {
                To = new IcEndpoint.Absolute(mapping.TargetSpaceId, mapping.TargetRange, selection.Plan.Mark),
                Fill = 0xFF,
                Sequence = 3,
            };
            selection = selection with { Plan = selection.Plan with { Post = [fill] } };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(source.Catalog.Require(), selection, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Equal("Operation 'post-fill' overlaps earlier operation 'pinned-runtime' in target space 'output-image'.", error.Subject);
        }
    }
}
