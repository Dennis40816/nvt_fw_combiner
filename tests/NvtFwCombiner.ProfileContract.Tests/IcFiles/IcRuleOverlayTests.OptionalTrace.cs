// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks optional branch proofs without granting authority to unrelated conditions.</summary>
public sealed partial class IcRuleOverlayTests
{
    /// <summary>The extended contract retains the complete base views and adds only the declared LDC source slice.</summary>
    [Fact]
    public void OptionalAbLdcViewsRetainEveryBaseView()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRule rule = catalog.Rules["ab-merge.nt51951"];
        IcViewContract original = rule.Contracts["nt51951-ab-merge"];
        IcViewContract extended = rule.Contracts["nt51951-ab-merge-with-ldc"];
        IcFacts ic = catalog.Ics["ic/nt51951.yaml"];
        IcLayout layout = ic.Layouts["nt51951-ab-merge-1024k-ab-merge-ic-count1-banks"];

        Assert.Equal(original.Views.Length + 1, extended.Views.Length);
        Assert.Equal(original.Views.Select(view => (view.Id, view.Space, Range: IcRuleRanges.Resolve(layout, view.Range))),
            extended.Views.Take(original.Views.Length).Select(view => (view.Id, view.Space, Range: IcRuleRanges.Resolve(layout, view.Range))));
        IcPhysicalView ldc = extended.Views[^1];
        Assert.Equal("ldc-source", ldc.Id);
        Assert.Equal("ldc-input", ldc.Space);
        IcAddressedRange actual = IcRuleRanges.Resolve(layout, ldc.Range);
        Assert.Equal("ldc-input", actual.Space);
        Assert.Equal(new NvtFwCombiner.Domain.Composition.ByteRange(0x41000, 0x1C000), actual.Range);
    }

    /// <summary>Only a failed presence predicate of a declared optional plan input can consume an inactive trace.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void InactiveTraceRequiresAnOptionalInputPredicate(bool selected, bool absent, bool expected)
    {
        (IcRuleSelection selection, IcRuleCompileRequest _) = OptionalExample(selected, false);
        WhenCondition<IcFactValue> condition = absent
            ? new WhenCondition<IcFactValue>.Absent("source-1", selection.Plan.Mark)
            : new WhenCondition<IcFactValue>.Present("source-1", selection.Plan.Mark);
        IcStep step = selection.Plan.Steps[0] with { When = new IcWhen([condition]) };

        Assert.Equal(expected, IcRuleSelector.InactiveOptionalInputs(step, selection));
        Assert.False(IcRuleSelector.InactiveOptionalInputs(step, selection with
        {
            Plan = selection.Plan with { UsesInputs = [] },
        }));
        Assert.False(IcRuleSelector.InactiveOptionalInputs(step, selection with
        {
            Layout = selection.Layout with
            {
                Inputs = selection.Layout.Inputs.SetItem("source-1", selection.Layout.Inputs["source-1"] with { Required = true }),
            },
        }));
    }
}
