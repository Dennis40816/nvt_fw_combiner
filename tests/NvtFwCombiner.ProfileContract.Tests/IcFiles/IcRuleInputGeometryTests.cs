// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks source policy lowering and the existing engine's normalization behavior.</summary>
public sealed partial class IcRuleInputGeometryTests
{
    /// <summary>Verifies exact-size input policy rejects both shorter and longer inputs.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ExactSizeRejectsBothShortAndLongInput(long actualLength)
    {
        IcBindingException error = Assert.Throws<IcBindingException>(() =>
            V2CompositionPlanCompiler.CreateRuleInputAddressSpace(Declaration("reject"), "input", actualLength, new SourceMark(1, 1)));

        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
    }

    /// <summary>Verifies exact-size input preserves bytes without normalization issues.</summary>
    [Fact]
    public void ExactSizePreservesBytesWithoutNormalization()
    {
        AddressSpace space = Space(Declaration("reject"), 2);

        CompositionExecutionResult result = Execute(space, [0x11, 0x22]);

        Assert.Equal(InputOversizePolicy.Reject, space.InputOversizePolicy);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal<byte>([0x11, 0x22], result.OutputBytes.ToArray());
        Assert.Empty(result.Issues);
    }

    /// <summary>Verifies truncation rejects short input and retains the engine warning when discarding excess bytes.</summary>
    [Fact]
    public void TruncationRejectsShortInputAndKeepsEngineWarningForLongInput()
    {
        IcInput declaration = Declaration("truncate-warning");
        _ = Assert.Throws<IcBindingException>(() => Space(declaration, 1));
        AddressSpace exact = Space(declaration, 2);
        AddressSpace longer = Space(declaration, 4);

        CompositionExecutionResult exactResult = Execute(exact, [0x11, 0x22]);
        CompositionExecutionResult longResult = Execute(longer, [0x11, 0x22, 0x33, 0x44]);

        Assert.Equal(2, longer.Length);
        Assert.Equal(InputOversizePolicy.TruncateWithWarning, longer.InputOversizePolicy);
        Assert.Equal<byte>([0x11, 0x22], longResult.OutputBytes.ToArray());
        Assert.Empty(exactResult.Issues);
        CompositionIssue warning = Assert.Single(longResult.Issues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceTruncated, warning.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
    }

    /// <summary>Verifies short input is padded with the declared byte to the declared capacity.</summary>
    [Fact]
    public void PaddingUsesDeclaredByteAndCapacity()
    {
        IcInput declaration = Declaration("reject") with { TooShort = "pad-warning", Padding = 0xEF };
        AddressSpace space = Space(declaration, 1);

        CompositionExecutionResult result = Execute(space, [0x11]);

        Assert.Equal(2, space.Length);
        Assert.Equal<byte?>(0xEF, space.InputPaddingByte);
        Assert.Equal<byte>([0x11, 0xEF], result.OutputBytes.ToArray());
        Assert.Empty(result.Issues);
    }

    /// <summary>Verifies coverage extraction retains declared container lengths and warns on unexpected input length.</summary>
    [Fact]
    public void CoverageRetainsExpectedContainersAndEngineWarning()
    {
        IcInput declaration = Declaration("coverage-warning") with
        {
            Sizes = [],
            MinimumLength = 2,
            ContainerSizes = [4],
        };
        _ = Assert.Throws<IcBindingException>(() => Space(declaration, 1));
        AddressSpace space = Space(declaration, 3);

        CompositionExecutionResult expected = Execute(space, [0x11, 0x22, 0x33, 0x44]);
        CompositionExecutionResult unexpected = Execute(space, [0x11, 0x22, 0x33]);

        Assert.Equal(2, space.Length);
        Assert.Equal(InputOversizePolicy.ExtractDeclaredRange, space.InputOversizePolicy);
        Assert.Equal<long>([4], space.ExpectedInputLengths);
        Assert.Equal<byte>([0x11, 0x22], expected.OutputBytes.ToArray());
        Assert.Empty(expected.Issues);
        CompositionIssue warning = Assert.Single(unexpected.Issues);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthUnexpected, warning.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
    }

    /// <summary>Verifies an artifact binding named after another slot cannot redirect copy sources.</summary>
    [Fact]
    public void BindingNamedAfterAnotherSlotCannotRedirectCopySource()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(catalog, "NT51926",
            "nt51926-standard-merge-gen-flash@nt51926-standard-merge-256k",
            new Dictionary<string, IcFactValue> { ["tp-input"] = IcFactValue.Boolean(true) }));
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("dp-input", "tp-input", 0x3C000),
             new IcResolvedInput("file-dp", "dp-input", 0x40000)], [],
            []);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        byte[] tp = new byte[0x3C000];
        byte[] dp = new byte[0x40000];
        Array.Fill(tp, (byte)0xAA);
        Array.Fill(dp, (byte)0xBB);
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["dp-input"] = tp, ["file-dp"] = dp }));

        Assert.Equal("dp-input", compiled.Plan.OrderedOperations[0].SourceSpaceId);
        Assert.Equal("file-dp", compiled.Plan.OrderedOperations[1].SourceSpaceId);
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(0xAA, result.OutputBytes.Span[0]);
        Assert.Equal(0xBB, result.OutputBytes.Span[^1]);
    }

    private static IcInput Declaration(string tooLong)
    {
        return new IcInput("input", "normal-ctrlram", true, [2], null, null,
            "reject", null, tooLong, 1, 1, []);
    }

    private static AddressSpace Space(IcInput declaration, long actualLength)
    {
        return V2CompositionPlanCompiler.CreateRuleInputAddressSpace(declaration, "input", actualLength, new SourceMark(1, 1));
    }

    private static CompositionExecutionResult Execute(AddressSpace space, byte[] bytes)
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", space.Length, 0),
            [space, new AddressSpace("output-image", space.Length, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy", 0, "input", new ByteRange(0, space.Length),
                "output-image", new ByteRange(0, space.Length), OverlapPolicy.Reject, "Copy normalized input")]);
        return CompositionEngine.Execute(plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["input"] = bytes }));
    }
}
