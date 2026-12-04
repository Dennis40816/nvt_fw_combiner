// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the complete CtrlRAM reference envelope with its trusted template route.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Exact references and longer standard/nonstandard references keep the same product plan.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x40000)]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x40001)]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x80000)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x80000)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x80001)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x100000)]
        public void CtrlRamReferenceEnvelopeMatchesProductPlan(string ic, string layout, int length)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            rule = rule with { Facts = rule.Facts.SetItem("reference-base.length", IcFactValue.Integer(length)) };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);

            Assert.Equal("PASS", comparison.Status);
            Assert.True(comparison.Compared, comparison.Detail);
            IcSourceEnvelope envelope = Assert.IsType<IcSourceEnvelope>(rule.Layout.SourceEnvelope);
            V2RuntimeReferenceReplaceSourceEnvelope product = ProductReferenceEnvelope(ic, rule.Layout.Size.Length!.Value);
            Assert.Equal<long>(product.ExpectedOuterLengths, envelope.Binding.ExpectedOuterLengths);
            Assert.Equal(product.UnexpectedLengthIssueCode, envelope.Binding.UnexpectedLengthIssueCode);
        }

        /// <summary>Both routes refuse a reference in the first nonstandard gap above the TP-work capacity.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace")]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace")]
        public void CtrlRamReferenceGapRefusalMatchesProduct(string ic, string layout)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            rule = rule with { Facts = rule.Facts.SetItem("reference-base.length", IcFactValue.Integer(0x37001)) };

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
                new IcRuleCompileRequest([new IcResolvedInput("reference-base", "reference-base", 0x37001)], [], []));

            Assert.Equal("BLOCKED", comparison.Status);
            Assert.StartsWith("existing CtrlRAM compiler:", comparison.Detail, StringComparison.Ordinal);
            _ = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(candidate);
        }
    }

    private static V2RuntimeReferenceReplaceSourceEnvelope ProductReferenceEnvelope(string ic, long capacity)
    {
        BuiltInV2Registration standard = BuiltInV2RegistrationRegistry.StandardMergeByIc[ic];
        SourceEnvelopeProfileBinding binding = standard.SourceEnvelopeBinding
            ?? throw new InvalidDataException("Product has no published reference envelope advisory.");
        return new V2RuntimeReferenceReplaceSourceEnvelope(capacity, binding.ExpectedOuterLengths, binding.UnexpectedLengthIssueCode);
    }

    private static V2RuntimeReferenceReplaceSourceEnvelope? ResolveProductReferenceEnvelope(CanonicalCtrlRamDefinition definition, long length)
    {
        IReadOnlyList<NvtFwCombiner.Domain.Firmware.FirmwareImageMap> maps = BuiltInV2BundleRegistry.All[definition.Route.BundleId].GetMapVariants(
            definition.Route.ProfileId, definition.Route.ProfileVersion, definition.Route.Key.IcId, ExperienceIds.CtrlRamReplace,
            out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        return CanonicalDynamicRouteInventory.TryResolveCtrlRamEnvelopeTemplate(definition.Route, maps, length,
            out NvtFwCombiner.Domain.Firmware.FirmwareImageMap? template, out SourceEnvelopeProfileBinding? envelope)
            ? new V2RuntimeReferenceReplaceSourceEnvelope(template.CapacityBytes, envelope.ExpectedOuterLengths, envelope.UnexpectedLengthIssueCode)
            : null;
    }
}
