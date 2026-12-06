// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the unpublished AB LDC backend against source declarations and an independent byte oracle.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs the bounded LDC comparison cases through the shared fixture.</summary>
    public sealed partial class Group06
    {
        /// <summary>Normal and Dummy merge one complete LDC file and retain the relocated TPB and processor imports.</summary>
        [Theory]
        [InlineData(true, 0x5D000)]
        [InlineData(false, 0x5D000)]
        [InlineData(true, 0x100001)]
        [InlineData(false, 0x100001)]
        public async Task LdcAbOverlayMatchesIndependentFullOutput(bool includeDp, int ldcLength)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcAbBackendCase(includeDp, ldcLength);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcAbInputs(rule, request);
            byte[] expected = LdcAbOracle(rule, inputs);
            CompositionPlan beforeProcessor = new(compiled.Plan.Initializations, compiled.Plan.OutputSpaceId,
                compiled.Plan.AddressSpaces, compiled.Plan.OrderedOperations.TakeWhile(static operation =>
                    operation.Kind != CompositionOperationKind.RunExternalProcessor));

            CompositionExecutionResult before = CompositionEngine.Execute(beforeProcessor, new CompositionExecutionInput(inputs));
            Assert.Equal(CompositionExecutionStatus.Succeeded, before.Status);
            Assert.Equal(expected, before.OutputBytes.ToArray());
            Assert.Equal(Math.Max(0x100000, ldcLength), compiled.Plan.OutputInitialization.Capacity);
            int calls = 0;
            CompositionExecutionResult after = await CompositionEngine.ExecuteAsync(compiled.Plan, new CompositionExecutionInput(inputs),
                (_, staged, _, _, _) =>
                {
                    calls++;
                    Assert.Equal(expected.AsSpan(0, 0x100000).ToArray(), staged.ToArray());
                    byte[] processed = staged.ToArray();
                    processed[0x8A100] = 0x51;
                    processed[0x8A110] = 0x52;
                    processed[0x8A130] = 0x53;
                    return ValueTask.FromResult(CompositionExternalProcessorResult.Success(processed));
                }, TestContext.Current.CancellationToken);
            expected[0x8A100] = 0x51;
            expected[0x8A110] = 0x52;
            expected[0x8A130] = 0x53;

            Assert.Equal(1, calls);
            Assert.Equal(CompositionExecutionStatus.Succeeded, after.Status);
            Assert.Equal(expected, after.OutputBytes.ToArray());
            Assert.Equal("unknown", Assert.Single(rule.Layout.Integrity, static item => item.Id == "header-crc").Kind);
            AssertLdcAbWriteAudit(compiled.Plan, includeDp, ldcLength);
        }

        /// <summary>Equal non-FF values warn while distinct values refuse the entire output before processing.</summary>
        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public async Task LdcAbOverlayOverlapUsesTheSharedAtomicPolicy(bool includeDp, bool equal)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcAbBackendCase(includeDp);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            Dictionary<string, byte[]> inputs = LdcAbInputs(rule, request);
            string other = includeDp ? "dp-ab-input" : "tp-a-input";
            inputs[other][0xA000] = 0x31;
            inputs["ldc-input"][0xA000] = equal ? (byte)0x31 : (byte)0x32;
            CompositionPlan transport = TransportPlan(compiled.Plan);

            CompositionExecutionResult result = await CompositionEngine.ExecuteAsync(transport,
                new CompositionExecutionInput(inputs), null, TestContext.Current.CancellationToken);

            Assert.Equal(equal ? CompositionExecutionStatus.Succeeded : CompositionExecutionStatus.Failed, result.Status);
            Assert.Equal(LdcAbOracle(rule, inputs), result.OutputBytes.ToArray());
            CompositionIssue overlap = Assert.Single(result.Issues, static issue => issue.ExclusiveMergeOverlap is not null);
            Assert.Equal(equal ? CompositionIssueCodes.ExecutionExclusiveMergeEqualValues
                : CompositionIssueCodes.ExecutionExclusiveMergeOverlap, overlap.Code);
            Assert.Equal(equal ? CompositionIssueSeverity.Warning : CompositionIssueSeverity.Error, overlap.Severity);
        }

        /// <summary>A selected short LDC fails input admission even in Dummy mode.</summary>
        [Theory]
        [InlineData(true, 0)]
        [InlineData(true, 0x5CFFF)]
        [InlineData(false, 0)]
        [InlineData(false, 0x5CFFF)]
        public void LdcAbOverlayRefusesShortInput(bool includeDp, int length)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcAbBackendCase(includeDp, length);

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
            Assert.Equal("ldc-input", error.Subject);
        }

        /// <summary>Missing LDC preserves every operation, validation and complete synthetic output on the published path.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void LdcAbOverlayAbsentRetainsExistingAbExpectations(bool includeDp)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(LdcAbLayout, false, includeDp);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection("NT51951", LdcAbLayout);
            CompiledComposition existing = Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), rule);
            IcCompiledRulePlan candidate = Comparison.CompileLdcCase(rule, request);

            Assert.Empty(NeutralPlanComparison.Compare(existing.Plan, candidate.Plan));
            Assert.Empty(NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, candidate.Validations));
            Assert.Empty(CompareNeutralExecution(TransportPlan(existing.Plan), TransportPlan(candidate.Plan)));
            Assert.DoesNotContain(candidate.Plan.OrderedOperations, static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
        }
    }

    private (IcRuleSelection Rule, IcRuleCompileRequest Request) LdcAbBackendCase(bool includeDp, int ldcLength = 0x5D000)
    {
        // Publication remains closed until the separate authoring and evidence work.
        // Exercise the actual raw rule, without inventing a published static trace.
        (IcRuleSelection seed, IcRuleCompileRequest request) = LdcCase(LdcAbLayout, false, includeDp);
        IcRuleSelection rule = seed with
        {
            Plan = products.Catalog.Rules[seed.Binding.RuleId].Plans[seed.Plan.Id],
            Layout = seed.Ic.Layouts[seed.Layout.Id],
            Facts = seed.Facts.SetItem("ldc-input", IcFactValue.String("selected")),
        };
        return (rule, request with { Inputs = [.. request.Inputs, new IcResolvedInput("ldc-input", "ldc-input", ldcLength)] });
    }

    private static Dictionary<string, byte[]> LdcAbInputs(IcRuleSelection rule, IcRuleCompileRequest request)
    {
        Dictionary<string, byte[]> inputs = request.Inputs.ToDictionary(static input => input.BindingId,
            static input => Enumerable.Repeat((byte)0xFF, checked((int)input.Length)).ToArray(), StringComparer.Ordinal);
        inputs["tp-a-input"][0xA000] = 0x31;
        inputs["tp-b-input"][0xA000] = 0x32;
        IcStep relocation = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Transform);
        int offset = checked((int)IcRuleRanges.Resolve(rule.Layout, relocation.From!).Range.Start);
        BinaryPrimitives.WriteUInt32LittleEndian(inputs["tp-b-input"].AsSpan(offset, 4), 0xD000);
        inputs["ldc-input"][0] = 0x61;
        inputs["ldc-input"][0x41000] = 0x62;
        inputs["ldc-input"][^1] = 0x63;
        return inputs;
    }

    private static byte[] LdcAbOracle(IcRuleSelection rule, Dictionary<string, byte[]> inputs)
    {
        IcStep relocation = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Transform);
        int offset = checked((int)IcRuleRanges.Resolve(rule.Layout, relocation.From!).Range.Start);
        byte[] relocated = [.. inputs["tp-b-input"]];
        uint value = BinaryPrimitives.ReadUInt32LittleEndian(relocated.AsSpan(offset, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(relocated.AsSpan(offset, 4), checked(value + (uint)relocation.Addend!.Value));
        Dictionary<string, byte[]> sources = new(inputs, StringComparer.Ordinal) { ["tp-b-work"] = relocated };
        IcStep overlay = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Overlay);
        List<(byte[] Bytes, int SourceStart, int DestinationStart, int Length)> windows = [];
        foreach (IcEndpoint source in overlay.OverlaySources.Where(source => sources.ContainsKey(source.Space)))
        {
            byte[] bytes = sources[source.Space];
            ByteRange range = source is IcEndpoint.WholeInput ? new ByteRange(0, bytes.Length)
                : IcRuleRanges.Resolve(rule.Layout, source).Range;
            ByteRange target = overlay.OverlayPlacements.TryGetValue(source.Space, out IcEndpoint? at)
                ? IcRuleRanges.Resolve(rule.Layout, at).Range : range;
            windows.Add((bytes, checked((int)range.Start), checked((int)target.Start), checked((int)range.Length)));
        }
        return ExclusiveMergeByteOracle.Evaluate(Math.Max(0x100000, inputs["ldc-input"].Length), 0xFF, windows);
    }

    private static void AssertLdcAbWriteAudit(CompositionPlan plan, bool includeDp, int ldcLength)
    {
        CompositionOperation overlay = Assert.Single(plan.OrderedOperations, static operation => operation.Kind == CompositionOperationKind.ExclusiveMerge);
        ByteRange[] overlayWrites = includeDp || ldcLength >= 0x100000
            ? [new ByteRange(0, Math.Max(0x100000, ldcLength))]
            : [new ByteRange(0, ldcLength), new ByteRange(0x8A000, 0x2D000)];
        Assert.Equal(overlayWrites, overlay.DeclaredWriteRanges);
        Assert.Equal(new ByteRange(0, plan.AddressSpaces.First(static space => space.AddressSpaceId == "ldc-input").Length),
            Assert.Single(overlay.ExclusiveMergeSlots, static slot => slot.SlotId == "ldc-input").DestinationRange);
        ExclusiveMergeSlot tpb = Assert.Single(overlay.ExclusiveMergeSlots, static slot => slot.SlotId == "tp-b-work");
        Assert.Equal(new ByteRange(0xA000, 0x2D000), tpb.SourceWindow);
        Assert.Equal(new ByteRange(0x8A000, 0x2D000), tpb.DestinationRange);
        CompositionOperation processor = Assert.Single(plan.OrderedOperations, static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(processor.ExternalProcessorInvocation);
        ByteRange[] writes = [new ByteRange(0x8A100, 4), new ByteRange(0x8A110, 4), new ByteRange(0x8A130, 4)];
        Assert.Equal("ab-combiner-work", processor.TargetSpaceId);
        Assert.Equal([new ByteRange(0, 0x100000)], invocation.AllowedReadRanges);
        Assert.Equal(writes, processor.DeclaredWriteRanges);
        CompositionOperation[] imports = [.. plan.OrderedOperations.Where(static operation => operation.SourceSpaceId == "ab-combiner-work")];
        Assert.Equal(writes, imports.Select(static operation => operation.TargetRange));
        Assert.All(imports, static operation => Assert.Equal(operation.SourceRange, operation.TargetRange));
        Assert.All(plan.OrderedOperations.Where(static operation => operation.TargetSpaceId == "output-image"), operation =>
            Assert.True(operation == overlay || imports.Contains(operation)));
    }
}
