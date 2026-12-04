// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises synthetic whole-file overlays through the existing Domain executor; this is not golden evidence.</summary>
public sealed class IcRuleWholeInputOverlayTests
{
    private const int Capacity = 8;
    private const string Output = CompositionAddressSpaceIds.OutputImage;
    private static readonly SourceMark Mark = new(1, 1);
    private const string OverlayDeclaration = """
        kind: "overlay"
        id: "ldc"
        overlap: "replace-existing"
        from:
          -
            space: "ldc-input"
            whole-file: true
        to:
          space: "output-image"
          region: "image"
        from-fields: []
        """;

    /// <summary>The production C# schema evaluator admits and binds the synthetic whole-file declaration.</summary>
    [Fact]
    public void WholeFileDeclarationPassesTheCSharpSchemaEvaluator()
    {
        IcFileSource source = Assert.Single(IcFileTreeLoaderTests.Snapshot(), static source => source.Path == "schema/rule.schema.json");
        using JsonDocument schema = JsonDocument.Parse(source.Text);
        using JsonDocument stepSchema = JsonDocument.Parse($$"""
            {"$ref":"#/$defs/step","$defs":{{schema.RootElement.GetProperty("$defs").GetRawText()}}}
            """);
        YamlMapping node = IcMetadataTestFactory.Parse(OverlayDeclaration);

        IcSchemaValidator.Validate(node, stepSchema.RootElement);
        IcStep step = IcRuleBinder.Step(node);

        Assert.Equal(IcStepKind.Overlay, step.Kind);
        Assert.Equal("ldc-input", Assert.Single(step.OverlaySources).Space);
    }

    /// <summary>Provides independent synthetic byte cases, including ignored FF, zero data and equal values.</summary>
    public static TheoryData<byte[], byte[], byte[], bool> ByteCases => new()
    {
        { [0x11, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], [0xFF, 0xFF],
          [0x11, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], false },
        { [0xFF, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], [0x00],
          [0x00, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], false },
        { [0x11, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], [0x11, 0x22],
          [0x11, 0x22, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], true },
        { [0xFF, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0xFF], [0x10, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x80],
          [0x10, 0xFF, 0xFF, 0x44, 0xFF, 0xFF, 0x77, 0x80], false },
        { [0xFF, 0xFF, 0xFF, 0x44, 0x55, 0xFF, 0x77, 0xFF], [0xFF, 0xFF, 0xFF, 0xFF, 0x99],
          [0xFF, 0xFF, 0xFF, 0x44, 0x99, 0xFF, 0x77, 0xFF], false },
    };

    /// <summary>An absent optional overlay changes neither the full plan fingerprint, write ranges nor output bytes.</summary>
    [Fact]
    public void UnselectedOptionalInputLeavesThePlanAndBytesIdentical()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(null);
        IcCompiledRulePlan baseline = Compile(selection with { Plan = selection.Plan with { Steps = selection.Plan.Steps.RemoveAt(2) } }, request);
        IcCompiledRulePlan actual = Compile(selection, request);
        byte[] dp = [0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88];
        byte[] tp = [0xFF, 0xAA];

        Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));
        Assert.Equal(baseline.Plan.OrderedOperations.SelectMany(static operation => operation.DeclaredWriteRanges),
            actual.Plan.OrderedOperations.SelectMany(static operation => operation.DeclaredWriteRanges));
        Assert.Equal<byte>([0x11, 0x22, 0x33, 0xFF, 0xAA, 0x66, 0x77, 0x88], Execute(actual.Plan, dp, tp, null).OutputBytes.ToArray());
        Assert.Equal(Execute(baseline.Plan, dp, tp, null).OutputBytes.ToArray(), Execute(actual.Plan, dp, tp, null).OutputBytes.ToArray());
    }

    /// <summary>FF contributes nothing, zero contributes data, and equal bytes retain the Domain warning.</summary>
    [Theory]
    [MemberData(nameof(ByteCases))]
    public void WholeFileBytesMatchTheIndependentOracle(byte[] dp, byte[] ldc, byte[] expected, bool equalWarning)
    {
        ArgumentNullException.ThrowIfNull(dp);
        ArgumentNullException.ThrowIfNull(ldc);
        ArgumentNullException.ThrowIfNull(expected);
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(ldc.Length);
        IcCompiledRulePlan compiled = Compile(selection, request);
        byte[] tp = [0x44, 0xFF];
        byte[] original = [.. ldc];

        CompositionExecutionResult result = Execute(compiled.Plan, dp, tp, ldc);

        Assert.Equal(expected, Oracle(dp, tp, ldc));
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(original, ldc);
        Assert.Equal<string>(equalWarning ? [CompositionIssueCodes.ExecutionExclusiveMergeEqualValues] : [],
            result.Issues.Select(static issue => issue.Code));
        AssertOverlayRanges(compiled.Plan, ldc.Length);
    }

    /// <summary>A conflict with the current DP plus TP result fails atomically even after an earlier non-conflicting byte.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(7)]
    public void DifferentBytesFailAtomicallyWithoutOutput(int conflictAddress)
    {
        byte[] dp = [0x11, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x77];
        byte[] tp = [0x44, 0xFF];
        byte[] ldc = [0xFF, 0x22, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];
        ldc[conflictAddress] = 0x99;
        byte[] originalDp = [.. dp];
        byte[] originalLdc = [.. ldc];
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(ldc.Length);
        IcCompiledRulePlan compiled = Compile(selection, request);

        CompositionExecutionResult result = Execute(compiled.Plan, dp, tp, ldc);

        Assert.Null(Oracle(dp, tp, ldc));
        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Empty(result.Mutations);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, issue.Code);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
        Assert.Equal(originalDp, dp);
        Assert.Equal(originalLdc, ldc);
        AssertOverlayRanges(compiled.Plan, ldc.Length);
    }

    /// <summary>Bytes below and above the former LDC window participate without a fixed-window restriction.</summary>
    [Fact]
    public void BytesOutsideTheFormerWindowParticipate()
    {
        const int capacity = 0x60000;
        byte[] dp = [.. Enumerable.Repeat((byte)0xFF, capacity)];
        byte[] ldc = [.. Enumerable.Repeat((byte)0xFF, capacity)];
        ldc[0x10] = 0x00;
        ldc[0x5FFFF] = 0xA5;
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(ldc.Length, capacity);
        IcCompiledRulePlan compiled = Compile(selection, request);

        CompositionExecutionResult result = Execute(compiled.Plan, dp, [0x44, 0xFF], ldc);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(Oracle(dp, [0x44, 0xFF], ldc), result.OutputBytes.ToArray());
        Assert.Equal(0x00, result.OutputBytes.Span[0x10]);
        Assert.Equal(0xA5, result.OutputBytes.Span[0x5FFFF]);
        AssertOverlayRanges(compiled.Plan, ldc.Length);
    }

    /// <summary>One byte beyond capacity is refused even when that byte would be ignored FF.</summary>
    [Fact]
    public void WholeFileLongerThanCapacityIsRefused()
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(Capacity + 1);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(new IcRuleCatalog([], [], []), selection, request),
            IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("image", error.Subject);
    }

    /// <summary>Different real file lengths change exact slot windows and the complete plan fingerprint.</summary>
    [Fact]
    public void ActualFileLengthReachesThePlanFingerprint()
    {
        (IcRuleSelection selection, IcRuleCompileRequest shortRequest) = Fixture(1);
        IcRuleCompileRequest longRequest = shortRequest with { Inputs = shortRequest.Inputs.SetItem(2, new IcResolvedInput("ldc-file", "ldc-input", Capacity)) };
        IcCompiledRulePlan shorter = Compile(selection, shortRequest);
        IcCompiledRulePlan longer = Compile(selection, longRequest);

        AssertOverlayRanges(shorter.Plan, 1);
        AssertOverlayRanges(longer.Plan, Capacity);
        Assert.NotEqual(CompiledComposition.FingerprintRulePlan(shorter.Plan), CompiledComposition.FingerprintRulePlan(longer.Plan));
    }

    /// <summary>Old metadata or window overlay forms remain refused rather than acquiring guessed semantics.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsupportedOverlayFormsStillFailClosed(bool metadata)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(1);
        IcStep overlay = selection.Plan.Steps[2];
        overlay = metadata ? overlay with { FromFields = ["version"] } : overlay with
        {
            OverlaySources = [new IcEndpoint.Region("ldc-input", "image", 0, null, Mark),
                new IcEndpoint.Region(Output, "image", 0, null, Mark)],
        };
        selection = selection with { Plan = selection.Plan with { Steps = selection.Plan.Steps.SetItem(2, overlay) } };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(new IcRuleCatalog([], [], []), selection, request),
            IcFileErrorCode.UnsupportedStepKind);
    }

    /// <summary>An explicitly selected invalid file is never treated as an absent optional input.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidSelectedFileLengthIsRefused(int length)
    {
        (IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(length);

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(new IcRuleCatalog([], [], []), selection, request),
            IcFileErrorCode.InvalidField);
    }

    private static IcCompiledRulePlan Compile(IcRuleSelection selection, IcRuleCompileRequest request)
    {
        return IcFileAssertions.Success(IcRuleCompiler.Compile(new IcRuleCatalog([], [], []), selection, request));
    }

    private static void AssertOverlayRanges(CompositionPlan plan, int length)
    {
        CompositionOperation overlay = Assert.Single(plan.OrderedOperations, static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
        Assert.Equal(Output, overlay.TargetSpaceId);
        Assert.Equal(new ByteRange(0, length), overlay.TargetRange);
        Assert.Equal<ByteRange>([new ByteRange(0, length)], overlay.DeclaredWriteRanges);
        Assert.Equal(OverlapPolicy.ReplaceExisting, overlay.OverlapPolicy);
        Assert.Collection(overlay.ExclusiveMergeSlots,
            current =>
            {
                Assert.Equal(Output, current.SourceSpaceId);
                Assert.Equal(new ByteRange(0, length), current.SourceWindow);
                Assert.Equal(new ByteRange(0, length), current.DestinationRange);
            },
            selected =>
            {
                Assert.Equal("ldc-file", selected.SourceSpaceId);
                Assert.Equal(new ByteRange(0, length), selected.SourceWindow);
                Assert.Equal(new ByteRange(0, length), selected.DestinationRange);
            });
    }

    private static CompositionExecutionResult Execute(CompositionPlan plan, byte[] dp, byte[] tp, byte[]? ldc)
    {
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal) { ["dp-file"] = dp, ["tp-file"] = tp };
        if (ldc is not null)
        {
            inputs.Add("ldc-file", ldc);
        }
        return CompositionEngine.Execute(plan, new CompositionExecutionInput(inputs));
    }

    // Independent synthetic byte oracle: DP is copied whole, TP overwrites its
    // two-byte window including FF, and only LDC uses ignored-byte conflict rules.
    private static byte[]? Oracle(byte[] dp, byte[] tp, byte[] ldc)
    {
        byte[] expected = [.. dp];
        tp.CopyTo(expected, 3);
        for (int address = 0; address < ldc.Length; address++)
        {
            if (ldc[address] == 0xFF)
            {
                continue;
            }
            if (expected[address] != 0xFF && expected[address] != ldc[address])
            {
                return null;
            }
            expected[address] = ldc[address];
        }
        return expected;
    }

    private static (IcRuleSelection Selection, IcRuleCompileRequest Request) Fixture(int? ldcLength, int capacity = Capacity)
    {
        IcInput dp = new("dp-input", "auxiliary", true, [], 1, null, "reject", null, "reject", 1, 1, []);
        IcInput tp = dp with { Id = "tp-input" };
        IcInput ldc = dp with { Id = "ldc-input", Required = false, MinimumCount = 0 };
        IcRegion image = new("image", "flash", new ByteRange(0, capacity), "image", "system", null, "explicit", null, "map", Mark);
        IcLayout layout = new("synthetic-layout", new IcExtent(capacity, null, null),
            ImmutableDictionary<string, IcRegion>.Empty.Add(image.Id, image),
            ImmutableDictionary<string, IcInput>.Empty.Add(dp.Id, dp).Add(tp.Id, tp).Add(ldc.Id, ldc),
            [], [], [], [], [], [], null, [], Mark);
        IcStep copyDp = new(IcStepKind.Copy, "dp", new IcWhen([]), OverlapPolicy.Reject, Mark)
        {
            From = new IcEndpoint.Absolute(dp.Id, new ByteRange(0, capacity), Mark),
            To = new IcEndpoint.Region(Output, image.Id, 0, null, Mark),
        };
        IcStep copyTp = new(IcStepKind.Copy, "tp", new IcWhen([]), OverlapPolicy.ReplaceExisting, Mark)
        {
            From = new IcEndpoint.Absolute(tp.Id, new ByteRange(0, 2), Mark),
            To = new IcEndpoint.Absolute(Output, new ByteRange(3, 2), Mark),
        };
        IcStep overlay = IcRuleBinder.Step(IcMetadataTestFactory.Parse(OverlayDeclaration));
        IcRulePlan plan = new("synthetic-plan", ExperienceIds.StandardMerge, [dp.Id, tp.Id, ldc.Id],
            new IcInitial(IcInitialKind.Blank, 0xFF, null, null, null, null), [], [], [], [], [copyDp, copyTp, overlay], [], Mark);
        IcNaming naming = new("synthetic-naming", "synthetic.bin", true, []);
        IcFacts ic = new("synthetic.yaml", ["SYNTHETIC"], null, [], []);
        IcRuleBinding binding = new("synthetic-binding", ["SYNTHETIC"], "synthetic-rule", [], [], Mark);
        ImmutableArray<IcResolvedInput> inputs = [new IcResolvedInput("dp-file", dp.Id, capacity), new IcResolvedInput("tp-file", tp.Id, 2)];
        inputs = ldcLength is { } length ? inputs.Add(new IcResolvedInput("ldc-file", ldc.Id, length)) : inputs;
        return (new IcRuleSelection(ic, binding, layout, plan, naming, []), new IcRuleCompileRequest(inputs, [], []));
    }
}
