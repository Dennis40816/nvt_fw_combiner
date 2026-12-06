// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks declaration lowering independently of IC identity and compares complete outputs.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>The longest captured file sets capacity, independently of which source owns the template.</summary>
    [Theory]
    [InlineData(16, 8, 8)]
    [InlineData(16, 24, 8)]
    [InlineData(16, 8, 32)]
    [InlineData(17, 12, 20)]
    public void LongestCapturedInputSetsOutputExtent(int first, int second, int third)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([first, second, third]);
        Dictionary<string, byte[]> inputs = Inputs(request);

        IcCompiledRulePlan compiled = Compile(selection, request);
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(Math.Max(first, Math.Max(second, third)), compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(0xFF, compiled.Plan.OutputInitialization.FillByte);
        Assert.Equal(CompositionOperationKind.ExclusiveMerge, Assert.Single(compiled.Plan.OrderedOperations).Kind);
        AssertCompleteOracle(request, inputs, result);
    }

    /// <summary>All contributors are compared together; zero is data and unequal values publish no output.</summary>
    [Theory]
    [InlineData(0, 0, CompositionExecutionStatus.Succeeded)]
    [InlineData(0, 1, CompositionExecutionStatus.Failed)]
    [InlineData(1, 0xFF, CompositionExecutionStatus.Succeeded)]
    public void AllContributorsUseTheExistingAtomicConflictRule(byte first, byte second, CompositionExecutionStatus status)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 16, 16]);
        Dictionary<string, byte[]> inputs = Inputs(request);
        inputs["source-0"][7] = first;
        inputs["source-1"][7] = second;

        CompositionExecutionResult result = CompositionEngine.Execute(Compile(selection, request).Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(status, result.Status);
        AssertCompleteOracle(request, inputs, result);
    }

    /// <summary>Input and declaration permutations preserve the full output for more than two contributors.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    public void AnyInputCountAndOrderAgreeWithTheOracle(int count)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([.. Enumerable.Repeat(16, count)]);
        Dictionary<string, byte[]> inputs = Inputs(request);
        CompositionExecutionResult baseline = CompositionEngine.Execute(Compile(selection, request).Plan, new CompositionExecutionInput(inputs));
        selection = selection with
        {
            Plan = selection.Plan with
            {
                Steps = [selection.Plan.Steps[0] with { OverlaySources = [.. selection.Plan.Steps[0].OverlaySources.Reverse()] }],
            },
        };
        request = request with { Inputs = [.. request.Inputs.Reverse()] };

        CompositionExecutionResult result = CompositionEngine.Execute(Compile(selection, request).Plan, new CompositionExecutionInput(inputs));

        AssertCompleteOracle(request, inputs, result);
        Assert.Equal(baseline.OutputBytes.ToArray(), result.OutputBytes.ToArray());
    }

    /// <summary>A long windowed input affects output length without contributing outside its declared window.</summary>
    [Fact]
    public void LongWindowedInputUsesCapturedLengthBeforeNormalization()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 32]);
        selection = Window(selection, 1, new ByteRange(4, 4));
        Dictionary<string, byte[]> inputs = Inputs(request);
        inputs["source-1"][4] = 0;
        inputs["source-1"][31] = 9;
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(32, 0xFF,
            [(inputs["source-0"], 0, 0, 16), (inputs["source-1"], 4, 4, 4)]);

        IcCompiledRulePlan compiled = Compile(selection, request);
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(inputs));

        Assert.Equal(32, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal(8, Assert.Single(compiled.Plan.AddressSpaces, static space => space.AddressSpaceId == "source-1").Length);
        Assert.Equal(16, compiled.SourceEnvelope?.ActualSourceLength);
        Assert.Equal(32, compiled.SourceEnvelope?.ActualOutputLength);
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }

    /// <summary>The target envelope never grants write authority in gaps between source participation windows.</summary>
    [Fact]
    public void DeclaredWriteAuthorityIsOnlyTheWindowUnion()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 16]);
        selection = Window(Window(selection, 0, new ByteRange(0, 2)), 1, new ByteRange(8, 2));

        CompositionOperation operation = Assert.Single(Compile(selection, request).Plan.OrderedOperations);

        Assert.Equal([new ByteRange(0, 2), new ByteRange(8, 2)], operation.DeclaredWriteRanges);
        Assert.Equal(new ByteRange(0, 10), operation.TargetRange);
    }

    /// <summary>A selected optional input requires captured bytes.</summary>
    [Theory]
    [InlineData(true, false)]
    public void OptionalSelectionCaptureMismatchIsTyped(bool selected, bool captured)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = OptionalExample(selected, captured);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(EmptyCatalog(), selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("source-1", error.Subject);
    }

    /// <summary>A captured optional input without a selected fact keeps the older conditional Copy behavior.</summary>
    [Fact]
    public void UnselectedOptionalCaptureRetainsConditionalCopyCompatibility()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = OptionalExample(false, true);
        SourceMark mark = selection.Plan.Mark;
        IcStep optionalCopy = new(IcStepKind.Copy, "optional-copy",
            new IcWhen([new WhenCondition<IcFactValue>.Present("source-1", mark)]), OverlapPolicy.Reject, mark)
        {
            From = new IcEndpoint.Absolute("source-1", new ByteRange(0, 16), mark),
            To = new IcEndpoint.Absolute("output-image", new ByteRange(0, 16), mark),
        };
        IcRuleSelection older = selection with
        {
            Plan = selection.Plan with
            {
                Initial = selection.Plan.Initial with { Length = new IcExtent(16, null, null) },
                Steps = [optionalCopy],
            },
        };

        IcCompiledRulePlan baseline = Compile(older, request);
        IcCompiledRulePlan overlay = Compile(selection, request);

        Assert.Empty(baseline.Plan.OrderedOperations);
        Assert.Equal(16, overlay.Plan.OutputInitialization.Capacity);
        Assert.Equal("source-0", Assert.Single(Assert.Single(overlay.Plan.OrderedOperations).ExclusiveMergeSlots).SlotId);
    }

    /// <summary>Omitting an optional input omits its slot rather than reading another input in its place.</summary>
    [Fact]
    public void AbsentOptionalSourceIsNotASlot()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = OptionalExample(false, false);

        IcCompiledRulePlan compiled = Compile(selection, request);

        Assert.Equal("source-0", Assert.Single(Assert.Single(compiled.Plan.OrderedOperations).ExclusiveMergeSlots).SlotId);
        Assert.Equal(16, compiled.Plan.OutputInitialization.Capacity);
    }

    /// <summary>Whole-file participation retains the existing minimum-length input check.</summary>
    [Fact]
    public void WholeInputRetainsDeclaredMinimumLength()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 8]);
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Inputs = selection.Layout.Inputs.SetItem("source-1", selection.Layout.Inputs["source-1"] with { MinimumLength = 9 }),
            },
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(EmptyCatalog(), selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal("source-1", error.Subject);
    }

    /// <summary>Metadata-driven overlay remains an explicit typed refusal.</summary>
    [Fact]
    public void MetadataOverlayIsNotSilentlyLowered()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 16]);
        selection = selection with
        {
            Plan = selection.Plan with
            {
                Steps = [selection.Plan.Steps[0] with { FromFields = ["fields.unresolved"] }],
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(EmptyCatalog(), selection, request), IcFileErrorCode.UnsupportedStepKind);
    }

    private static IcRuleSelection Window(IcRuleSelection selection, int index, ByteRange range)
    {
        IcStep step = selection.Plan.Steps[0];
        return selection with
        {
            Layout = selection.Layout with
            {
                Inputs = selection.Layout.Inputs.SetItem(step.OverlaySources[index].Space,
                    selection.Layout.Inputs[step.OverlaySources[index].Space] with { MinimumLength = range.EndExclusive }),
            },
            Plan = selection.Plan with
            {
                Steps = [step with { OverlaySources = step.OverlaySources.SetItem(index,
                    new IcEndpoint.Absolute(step.OverlaySources[index].Space, range, selection.Plan.Mark)) }],
            },
        };
    }

    private static void AssertCompleteOracle(IcRuleCompileRequest request, Dictionary<string, byte[]> inputs, CompositionExecutionResult result)
    {
        byte[] expected = ExclusiveMergeByteOracle.Evaluate(checked((int)request.Inputs.Max(static input => input.Length)), 0xFF,
            [.. request.Inputs.Select(input => (inputs[input.BindingId], 0, 0, checked((int)input.Length)))]);
        Assert.Equal(expected.Length == 0 ? CompositionExecutionStatus.Failed : CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }

    private static Dictionary<string, byte[]> Inputs(IcRuleCompileRequest request)
    {
        return request.Inputs.Select((input, index) =>
        {
            byte[] bytes = new byte[checked((int)input.Length)];
            Array.Fill(bytes, (byte)0xFF);
            bytes[index] = (byte)index;
            return (input.BindingId, bytes);
        }).ToDictionary(static pair => pair.BindingId, static pair => pair.bytes, StringComparer.Ordinal);
    }

    private static IcCompiledRulePlan Compile(IcRuleSelection selection, IcRuleCompileRequest request)
    {
        return IcFileAssertions.Success(IcRuleCompiler.Compile(EmptyCatalog(), selection, request));
    }

    private static IcRuleCatalog EmptyCatalog()
    {
        return new IcRuleCatalog([], [], []);
    }

    private static (IcRuleSelection Selection, IcRuleCompileRequest Request) OptionalExample(bool selected, bool captured)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Example([16, 24]);
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Inputs = selection.Layout.Inputs.SetItem("source-1",
                    selection.Layout.Inputs["source-1"] with { Required = false, MinimumCount = 0 }),
            },
            Facts = selected ? selection.Facts : selection.Facts.Remove("source-1"),
        };
        return (selection, captured ? request : request with { Inputs = [request.Inputs[0]] });
    }

    private static (IcRuleSelection Selection, IcRuleCompileRequest Request) Example(int[] lengths)
    {
        SourceMark mark = new(1, 1);
        ImmutableArray<IcResolvedInput> inputs = [.. lengths.Select((length, index) =>
            new IcResolvedInput(FormattableString.Invariant($"source-{index}"), FormattableString.Invariant($"source-{index}"), length))];
        IcLayout layout = new("synthetic-map", new IcExtent(16, null, null),
            ImmutableDictionary<string, IcRegion>.Empty.Add("root", new IcRegion("root", "flash", new ByteRange(0, 16),
                "image", "dp", null, null, null, "map", mark)),
            inputs.ToImmutableDictionary(static input => input.SlotId, static input => new IcInput(input.SlotId, "source", true,
                [], 1, null, "reject", null, "coverage-warning", 1, 1, [16]), StringComparer.Ordinal),
            [], [], [], [], [], [], null, [], mark)
        {
            SourceEnvelope = new IcSourceEnvelope(new SourceEnvelopeProfileBinding("source-0", "synthetic-map", "root", false,
                [16, 32, 64], "SYNTHETIC_LENGTH_WARNING"), false, mark),
        };
        IcRulePlan plan = new("overlay", ExperienceIds.StandardMerge, [.. inputs.Select(static input => input.SlotId)],
            new IcInitial(IcInitialKind.Blank, 0xFF, "source-0", new IcExtent(null, null, null) { LongestInputLength = true },
                "root", new IcExtent(null, "output", null)), [], [], [], [],
            [new IcStep(IcStepKind.Overlay, "merge", new IcWhen([]), OverlapPolicy.Reject, mark)
            {
                To = new IcEndpoint.Region("output-image", "root", 0, null, mark),
                OverlaySources = [.. inputs.Select(input => new IcEndpoint.WholeInput(input.SlotId, mark))],
            }], [], mark);
        IcFacts ic = new("synthetic.yaml", ["SYNTHETIC"], null, [], []);
        IcRuleSelection selection = new(ic, new IcRuleBinding("binding", ["SYNTHETIC"], "rule", [], [], mark), layout, plan,
            new IcNaming("name", "output.bin", true, []), inputs.ToImmutableDictionary(static input => input.SlotId,
                static _ => IcFactValue.Boolean(true), StringComparer.Ordinal));
        return (selection, new IcRuleCompileRequest(inputs, [], []));
    }
}
