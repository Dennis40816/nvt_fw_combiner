// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Preserves declared address-space order independently of initialization order.</summary>
public sealed partial class IcRuleBankCompilerTests
{
    /// <summary>Every Perfect-family layout publishes its declared mutable-space order.</summary>
    [Theory]
    [InlineData("NT51919", "nt51919-ab-merge-alias@nt51919-ab-merge-512k")]
    [InlineData("NT51929", "nt51929-ab-merge@nt51929-ab-merge-512k")]
    [InlineData("NT51932", "nt51932-ab-merge@nt51932-ab-merge-512k")]
    public void DeclaredMutableSpaceOrderPreservesTheCompletePlan(string ic, string binding)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, binding);
        IcRuleCompileRequest request = IcRuleBankTestSupport.MergeRequest(selection);
        IcRuleSelection reversed = selection with
        {
            Layout = selection.Layout with { MutableSpaceOrder = [.. selection.Layout.MutableSpaceOrder.Reverse()] },
        };
        IcCompiledRulePlan baseline = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, reversed, request));

        IcCompiledRulePlan result = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal<string>(["dp-ab-input", "tp-a-input", "tp-b-input", "tp-b-work", "output-image"],
            result.Plan.AddressSpaces.Select(static space => space.AddressSpaceId));
        Assert.Equal<string>(["output-image", "tp-b-work"],
            result.Plan.Initializations.Select(static initial => initial.TargetSpaceId));
        Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan), CompiledComposition.FingerprintRulePlan(result.Plan));
        Assert.NotEqual(baseline.Plan.AddressSpaces.Select(static space => space.AddressSpaceId),
            result.Plan.AddressSpaces.Select(static space => space.AddressSpaceId));
    }

    /// <summary>Missing, duplicated, immutable or unknown members cannot define a publication order.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("immutable")]
    [InlineData("unknown")]
    public void MutableSpaceOrderRequiresEveryMutableSpaceExactlyOnce(string mutation)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Common(catalog);
        selection = selection with
        {
            Layout = selection.Layout with
            {
                MutableSpaceOrder = mutation switch
                {
                    "missing" => ["tp-b-work"],
                    "duplicate" => ["tp-b-work", "tp-b-work"],
                    "immutable" => ["tp-b-work", "tp-b-input"],
                    "unknown" => ["tp-b-work", "undeclared-work"],
                    _ => throw new ArgumentException("Unknown mutation.", nameof(mutation)),
                },
            },
        };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            IcRuleBankTestSupport.MergeRequest(selection)), IcFileErrorCode.InvalidField);

        Assert.Equal("mutable-space-order", error.Subject);
    }
}
