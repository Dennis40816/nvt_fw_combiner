// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Protects mutable source windows and their independent placement admission.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>A synthetic mutable work window can be placed independently through the existing merge engine.</summary>
    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void SyntheticWorkWindowHasIndependentPlacement(int placementLength, bool valid)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16]);
        SourceMark mark = selection.Plan.Mark;
        IcStep overlay = selection.Plan.Steps[0] with
        {
            OverlaySources = [new IcEndpoint.Absolute("synthetic-work", new ByteRange(0, 4), mark)],
            OverlayPlacements = [new IcEndpoint.Absolute("output-image", new ByteRange(8, placementLength), mark)],
        };
        selection = selection with
        {
            Layout = selection.Layout with { SourceEnvelope = null },
            Plan = selection.Plan with
            {
                Initial = selection.Plan.Initial with { Length = new IcExtent(16, null, null), SizeWithoutSource = null },
                Pre = [new IcStep(IcStepKind.Initialize, null, new IcWhen([]), null, mark)
                {
                    InitializeTargetSpace = "synthetic-work",
                    Initial = new IcInitial(IcInitialKind.Blank, 0x42, null, new IcExtent(4, null, null), null, null),
                }],
                Steps = [overlay],
            },
        };
        IcFileResult<IcCompiledRulePlan> compilation = IcRuleCompiler.Compile(EmptyCatalog(), selection, request);
        if (!valid)
        {
            _ = IcFileAssertions.Failure(compilation, IcFileErrorCode.RegionOutsideParent);
            return;
        }

        IcCompiledRulePlan compiled = IcFileAssertions.Success(compilation);
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(Inputs(request)));
        byte[] expected = new byte[16];
        expected.AsSpan().Fill(0xFF);
        expected.AsSpan(8, 4).Fill(0x42);

        Assert.True(result.OutputBytes.Span.SequenceEqual(expected), "Synthetic mutable-window placement oracle");
    }
}
