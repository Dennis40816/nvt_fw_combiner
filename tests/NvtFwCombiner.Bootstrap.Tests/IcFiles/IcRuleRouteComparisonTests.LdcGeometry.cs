// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks output extent against declared whole-file and fixed-window participants.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs the bounded LDC comparison cases through the shared fixture.</summary>
    public sealed partial class Group06
    {
        /// <summary>TP bytes outside its window never extend output, while whole-file LDC still can.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, true, false)]
        [InlineData(LdcStandard1024Layout, true, false)]
        [InlineData(LdcAbLayout, true, false)]
        [InlineData(LdcAbLayout, false, false)]
        [InlineData(LdcStandard512Layout, true, true)]
        [InlineData(LdcStandard1024Layout, true, true)]
        [InlineData(LdcAbLayout, true, true)]
        [InlineData(LdcAbLayout, false, true)]
        public void LdcOutputLengthIgnoresTpTailBeyondDeclaredWindow(string layout, bool includeDp, bool includeLdc)
        {
            ArgumentNullException.ThrowIfNull(layout);
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, includeLdc, includeDp, 0x100002);
            IcCompiledRulePlan baseline = Comparison.CompileLdcCase(rule, request);
            IcRuleCompileRequest longer = request with
            {
                Inputs = [.. request.Inputs.Select(static input => input.SlotId is "tp-input" or "tp-a-input" or "tp-b-input"
                    ? input with { Length = 0x100003 } : input)],
            };
            IcCompiledRulePlan candidate = Comparison.CompileLdcCase(rule, longer);
            Dictionary<string, byte[]> inputs = !includeLdc ? LdcSyntheticInputs(request)
                : layout == LdcAbLayout ? LdcAbInputs(rule, request) : LdcCompatibleInputs(request);
            Dictionary<string, byte[]> longInputs = inputs.ToDictionary(static pair => pair.Key,
                pair => new byte[checked((int)longer.Inputs.Single(input => input.BindingId == pair.Key).Length)], StringComparer.Ordinal);
            foreach ((string id, byte[] bytes) in inputs)
            {
                Array.Fill(longInputs[id], (byte)0x73);
                bytes.CopyTo(longInputs[id], 0);
            }
            CompositionExecutionResult expected = CompositionEngine.Execute(TransportPlan(baseline.Plan), new CompositionExecutionInput(inputs));
            CompositionExecutionResult actual = CompositionEngine.Execute(TransportPlan(candidate.Plan), new CompositionExecutionInput(longInputs));

            Assert.Equal(includeLdc ? 0x100002 : layout == LdcStandard512Layout ? 0x80000 : 0x100000,
                candidate.Plan.OutputInitialization.Capacity);
            Assert.Equal(CompositionExecutionStatus.Succeeded, expected.Status);
            Assert.Equal(CompositionExecutionStatus.Succeeded, actual.Status);
            Assert.Equal(expected.OutputBytes.ToArray(), actual.OutputBytes.ToArray());
        }
    }
}
