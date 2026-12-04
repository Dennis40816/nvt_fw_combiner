// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks approved Standard LDC declarations with synthetic bytes, not golden evidence.</summary>
public sealed class Nt51951StandardLdcTests
{
    private readonly IcRuleCatalog _catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot(includeCatalog: true)));

    /// <summary>Every Standard capacity retains its published no-LDC plan, ranges and complete bytes.</summary>
    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public void AbsentLdcRetainsPublishedFingerprintAndBytes(int kib)
    {
        (IcPublishedRoute route, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(kib, null);
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(_catalog, selection, request));
        byte[] dp = Filled(kib * 1024, 0x12);
        byte[] tp = Filled(0x37000, 0x34);
        tp[0xA001] = 0xFF;
        byte[] expected = [.. dp];
        tp.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));

        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan,
            new CompositionExecutionInput(new Dictionary<string, byte[]> { ["dp-input"] = dp, ["tp-input"] = tp }));

        Assert.Equal(route.Publication.Selections[0].V2PlanFingerprint, CompiledComposition.FingerprintRulePlan(compiled.Plan));
        Assert.Equal<ByteRange>([new(0, dp.Length), new(0xA000, 0x2D000)],
            compiled.Plan.OrderedOperations.SelectMany(static operation => operation.DeclaredWriteRanges));
        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }

    /// <summary>The entire selected file, including zero and both old-window boundaries, reaches the existing executor.</summary>
    [Theory]
    [InlineData(256, 1)]
    [InlineData(256, 0x40000)]
    [InlineData(512, 0x60000)]
    [InlineData(512, 0x80000)]
    [InlineData(1024, 0x100000)]
    public void SelectedLengthAndWholeFileBytesReachContractAndGeometry(int kib, int length)
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(kib, length);
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(_catalog, selection, request));
        byte[] dp = Filled(kib * 1024, 0xFF);
        byte[] tp = Filled(0x37000, 0xFF);
        byte[] ldc = Filled(length, 0xFF);
        ldc[0] = 0;
        ldc[^1] = 0x73;
        byte[] expected = Filled(dp.Length, 0xFF);
        ldc.CopyTo(expected, 0);
        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(
            new Dictionary<string, byte[]> { ["dp-input"] = dp, ["tp-input"] = tp, ["ldc-input"] = ldc }));
        CompiledInputContract contract = IcFileAssertions.Success(IcContractProjector.Project(selection, compiled, request.Inputs).InputContract);

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        AddressSpace geometry = Assert.Single(compiled.Plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input");
        Assert.Equal(length, geometry.Length);
        Assert.Equal(InputOversizePolicy.Reject, geometry.InputOversizePolicy);
        Assert.Empty(geometry.ExpectedInputLengths);
        Assert.Equal(length, Assert.IsType<CompiledSourceViewCoverageInputLengthRequirement>(
            Assert.Single(contract.Slots, static slot => slot.SlotId == "ldc-input").LengthRequirement).RequiredEndExclusive);
        CompositionOperation overlay = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
        Assert.Equal(new ByteRange(0, length), Assert.Single(overlay.DeclaredWriteRanges));
        Assert.All(overlay.ExclusiveMergeSlots, slot => Assert.Equal(new ByteRange(0, length), slot.DestinationRange));
        Assert.DoesNotContain(compiled.Validations, static validation => validation.IssueCode == "LDC_UNIFORM_CONTENT_WARNING");
    }

    /// <summary>A changed selected byte conflicts with the completed DP/TP image and publishes no output.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0xA000)]
    [InlineData(0x5D000)]
    public void ConflictFailsWithoutOutput(int address)
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(512, address + 1);
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(_catalog, selection, request));
        byte[] ldc = Filled(address + 1, 0xFF);
        ldc[address] = 0;

        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(
            new Dictionary<string, byte[]>
            {
                ["dp-input"] = Filled(0x80000, 0x12),
                ["tp-input"] = Filled(0x37000, 0x34),
                ["ldc-input"] = ldc,
            }));

        Assert.Equal(CompositionExecutionStatus.Failed, result.Status);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeOverlap, Assert.Single(result.Issues).Code);
    }

    /// <summary>Capacity excess and empty selections fail rather than being clipped or omitted.</summary>
    [Theory]
    [InlineData(256, 0)]
    [InlineData(256, 0x40001)]
    [InlineData(512, 0x80001)]
    [InlineData(1024, 0x100001)]
    public void InvalidLengthIsRefused(int kib, int length)
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(kib, length);

        IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(_catalog, selection, request)).Error;

        Assert.Equal(length == 0 ? IcFileErrorCode.InvalidField : IcFileErrorCode.RegionOutsideParent, error.Code);
    }

    /// <summary>A captured whole input cannot be silently ignored by an unselected contract slot.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(0x40001)]
    public void UnselectedWholeInputCaptureIsRefused(int length)
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(256, null);
        request = request with { Inputs = [.. request.Inputs, new IcResolvedInput("ldc-input", "ldc-input", length)] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(_catalog, selection, request), IcFileErrorCode.DanglingReference);

        Assert.Equal("ldc-input", error.Subject);
    }

    /// <summary>A selected whole-input contract slot requires its actual capture.</summary>
    [Fact]
    public void SelectedWholeInputWithoutCaptureIsRefused()
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(256, 1);
        request = request with { Inputs = [.. request.Inputs.Where(static input => input.SlotId != "ldc-input")] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(_catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("ldc-input", error.Subject);
    }

    /// <summary>The original no-LDC preservation proof never certifies a newly selected header contributor.</summary>
    [Fact]
    public void SelectedLdcRetainsUnknownHeaderIntegrity()
    {
        (IcPublishedRoute _, IcRuleSelection absent, IcRuleCompileRequest _) = Fixture(256, null);
        (IcPublishedRoute _, IcRuleSelection selected, IcRuleCompileRequest _) = Fixture(256, 1);

        Assert.Equal("preserve", Assert.Single(absent.Layout.Integrity, static item => item.Id == "header-crc").Kind);
        Assert.Equal("unknown", Assert.Single(selected.Layout.Integrity, static item => item.Id == "header-crc").Kind);
    }

    /// <summary>Whole-file extent follows the actual DP envelope rather than the template capacity.</summary>
    [Theory]
    [InlineData(0x37001)]
    [InlineData(0x90000)]
    public void ResizedDpEnvelopeBoundsTheWholeInput(int capacity)
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(256, capacity);
        request = request with { Inputs = [.. request.Inputs.Select(input => input.SlotId == "dp-input" ? input with { Length = capacity } : input)] };

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(_catalog, selection, request));

        Assert.Equal(capacity, compiled.SourceEnvelope!.ActualOutputLength);
        CompositionOperation overlay = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
        Assert.Equal(new ByteRange(0, capacity), Assert.Single(overlay.DeclaredWriteRanges));
        request = request with { Inputs = [.. request.Inputs.Select(input => input.SlotId == "ldc-input" ? input with { Length = capacity + 1 } : input)] };
        _ = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(_catalog, selection, request));
    }

    /// <summary>FF is ignored, equal data warns, zero is data, and TP still clears DP before LDC.</summary>
    [Fact]
    public void OverlayRetainsDpTpOrderAndIndependentByteOracle()
    {
        (IcPublishedRoute _, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(256, 0xA002);
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(_catalog, selection, request));
        byte[] dp = Filled(0x40000, 0xFF);
        dp[0] = 0x12;
        dp[1] = 0x22;
        dp[0xA000] = 0x56;
        byte[] tp = Filled(0x37000, 0xFF);
        tp[0xA001] = 0x34;
        byte[] ldc = Filled(0xA002, 0xFF);
        ldc[0] = 0x12;
        ldc[0xA000] = 0;
        byte[] expected = Filled(0x40000, 0xFF);
        expected[0] = 0x12;
        expected[1] = 0x22;
        expected[0xA000] = 0;
        expected[0xA001] = 0x34;

        CompositionExecutionResult result = CompositionEngine.Execute(compiled.Plan, new CompositionExecutionInput(
            new Dictionary<string, byte[]> { ["dp-input"] = dp, ["tp-input"] = tp, ["ldc-input"] = ldc }));

        Assert.Equal(CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(CompositionIssueCodes.ExecutionExclusiveMergeEqualValues, Assert.Single(result.Issues).Code);
    }

    /// <summary>A declared synthetic template is verified completely before its actual length is bound.</summary>
    [Fact]
    public void TemplateBindingRetainsFingerprintAndSelectionRefusals()
    {
        (IcPublishedRoute route, IcRuleSelection selection, IcRuleCompileRequest request) = Fixture(512, 1);
        IcCompiledRulePlan template = IcFileAssertions.Success(IcRuleCompiler.Compile(_catalog, selection, request));
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0] with
        {
            Facts = selection.Facts,
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(template.Plan),
        };
        route = route with { Publication = route.Publication with { Selections = [declaration] } };
        request = request with { Inputs = [.. request.Inputs.Select(static input => input.SlotId == "ldc-input" ? input with { Length = 17 } : input)] };

        (IcCompiledRulePlan plan, IcPublishedPlanAdmission admission) = IcFileAssertions.Success(
            IcPublishedPlanBinding.CompileMapBound(route, declaration, _catalog, selection, request));

        Assert.NotNull(admission.Binding);
        Assert.Equal(17, Assert.Single(plan.Plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input").Length);
        Assert.NotEqual(declaration.V2PlanFingerprint, admission.Binding.PlanFingerprint);
        IcCatalogSelectionDeclaration wrong = declaration with { V2PlanFingerprint = new string('0', 64) };
        IcPublishedRoute changed = route with { Publication = route.Publication with { Selections = [wrong] } };
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, IcFileAssertions.Success(
            IcPublishedPlanBinding.CompileMapBound(changed, wrong, _catalog, selection, request)).Admission.Refusal!.Kind);
        IcRuleCompileRequest invalidLength = request with
        {
            Inputs = [.. request.Inputs.Select(static input => input.SlotId == "ldc-input" ? input with { Length = 0 } : input)],
        };
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, IcFileAssertions.Success(
            IcPublishedPlanBinding.CompileMapBound(changed, wrong, _catalog, selection, invalidLength)).Admission.Refusal!.Kind);
        _ = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure>(
            IcPublishedPlanBinding.CompileMapBound(route, declaration, _catalog, selection, invalidLength));
        Assert.Equal(IcPublishedPlanRefusalKind.SelectionNotDeclared, IcFileAssertions.Success(
            IcPublishedPlanBinding.CompileMapBound(route, wrong, _catalog, selection, request)).Admission.Refusal!.Kind);
        IcRuleSelection changedTemplate = selection with { Plan = selection.Plan with { Initial = selection.Plan.Initial with { Fill = 0xFF } } };
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, IcFileAssertions.Success(
            IcPublishedPlanBinding.CompileMapBound(route, declaration, _catalog, changedTemplate, request)).Admission.Refusal!.Kind);
    }

    private (IcPublishedRoute Route, IcRuleSelection Selection, IcRuleCompileRequest Request) Fixture(int kib, int? length)
    {
        string layout = $"nt51951-standard-merge-{kib}k";
        IcPublishedRoute route = _catalog.PublishedRoutes.First(row => row.Publication.Axes.MapVariant == layout);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selection = IcFileAssertions.Success(IcRuleSelector.Select(_catalog, "NT51951", declaration.BindingId,
            length is null ? declaration.Facts : declaration.Facts.SetItem("ldc-input", IcFactValue.String("selected"))));
        IcRuleCompileRequest request = new([new IcResolvedInput("dp-input", "dp-input", kib * 1024),
            new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);
        return (route, selection, length is { } actual
            ? request with { Inputs = [.. request.Inputs, new IcResolvedInput("ldc-input", "ldc-input", actual)] } : request);
    }

    private static byte[] Filled(int length, byte value)
    {
        byte[] bytes = new byte[length];
        Array.Fill(bytes, value);
        return bytes;
    }
}
