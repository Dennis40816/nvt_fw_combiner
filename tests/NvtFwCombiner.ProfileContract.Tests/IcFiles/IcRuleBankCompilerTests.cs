// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Numerics;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises AB lowering without weakening the physical partition contract.</summary>
public sealed partial class IcRuleBankCompilerTests
{
    /// <summary>Common AB retains clone, relocation and publication order for every perfect-family alias.</summary>
    [Theory]
    [InlineData("NT51919", "nt51919-ab-merge-alias@nt51919-ab-merge-512k")]
    [InlineData("NT51929", "nt51929-ab-merge@nt51929-ab-merge-512k")]
    [InlineData("NT51932", "nt51932-ab-merge@nt51932-ab-merge-512k")]
    public void CommonAbCompilesOverlappingFacetsAsViews(string ic, string binding)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, binding);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, IcRuleBankTestSupport.MergeRequest(selection)));

        Assert.NotEmpty(selection.Layout.RegionIssues);
        Assert.Equal(0x80000, compiled.Plan.OutputInitialization.Capacity);
        Assert.Equal<string>(["copy-dp-ab-image", "copy-tpa", "relocate-tpb-ilm", "relocate-tpb-dlm",
            "relocate-tpb-diff", "copy-tpb"], compiled.Plan.OrderedOperations.Select(static operation => operation.OperationId));
        Assert.Equal<string>(["output-image", "tp-b-work"], compiled.Plan.Initializations.Select(static initial => initial.TargetSpaceId));
        Assert.Equal<BigInteger>([new(0x40000), new(0x40000), new(0x40000)],
            compiled.Plan.OrderedOperations.Where(static operation => operation.Kind == CompositionOperationKind.TransformScalar)
                .Select(static operation => operation.ScalarTransform!.Addend));
        Assert.Equal(new ByteRange(0x47000, 0x39000), compiled.Plan.OrderedOperations[^1].TargetRange);
    }

    /// <summary>Shortening a bank view by one byte rejects incomplete physical coverage.</summary>
    [Fact]
    public void BankViewExcludingLastPhysicalByteFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Common(catalog);
        IcRegion bank = selection.Layout.Regions["b-bank"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(bank.Id, bank with { Range = new ByteRange(bank.Range.Start, bank.Range.Length - 1) }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            IcRuleBankTestSupport.MergeRequest(selection)), IcFileErrorCode.RegionOutsideLayout);
    }

    /// <summary>Extending a bank view by one byte cannot create implicit uncovered space.</summary>
    [Fact]
    public void BankViewIncludingOneExtraByteFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Common(catalog);
        IcRegion bank = selection.Layout.Regions["b-bank"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(bank.Id, bank with { Range = new ByteRange(bank.Range.Start, bank.Range.Length + 1) }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            IcRuleBankTestSupport.MergeRequest(selection)), IcFileErrorCode.RegionOutsideLayout);
    }

    /// <summary>A B-bank child cannot claim A as its parent when facets are projected away.</summary>
    [Fact]
    public void FacetProjectionPreservesDeclaredParentContainment()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Common(catalog);
        IcRegion child = selection.Layout.Regions["tpb-code"];
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Regions = selection.Layout.Regions.SetItem(child.Id, child with { Parent = "a-bank" }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            IcRuleBankTestSupport.MergeRequest(selection)), IcFileErrorCode.RegionOutsideParent);
    }

    /// <summary>A bank locator that disagrees with its named view is rejected.</summary>
    [Fact]
    public void BankStartOneBytePastDeclaredViewFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Common(catalog);
        selection = selection with
        {
            Layout = selection.Layout with { Banks = [new IcBank("a-bank", 0), new IcBank("b-bank", 0x40001)] },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            IcRuleBankTestSupport.MergeRequest(selection)), IcFileErrorCode.InvalidField);
    }

    /// <summary>One byte at the output end is valid while its exclusive end is rejected by Domain.</summary>
    [Theory]
    [InlineData(0x7FFFF, true)]
    [InlineData(0x80000, false)]
    public void LastBankByteUsesHalfOpenOutputBounds(long target, bool valid)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Common(catalog);
        IcStep boundary = new(IcStepKind.Copy, "boundary", new IcWhen([]), OverlapPolicy.ReplaceExisting, selection.Plan.Mark)
        {
            From = new IcEndpoint.Absolute("tp-b-input", new ByteRange(0x3FFFF, 1), selection.Plan.Mark),
            To = new IcEndpoint.Absolute("output-image", new ByteRange(target, 1), selection.Plan.Mark),
        };
        selection = selection with { Plan = selection.Plan with { Post = [boundary] } };

        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, selection, IcRuleBankTestSupport.MergeRequest(selection));

        Assert.Equal(valid, result is IcFileResult<IcCompiledRulePlan>.Success);
    }

    /// <summary>AB Replace must not silently compile its empty outer steps without byte-based bank admission.</summary>
    [Fact]
    public void BankReplaceWithoutVerifiedLocalPlansRemainsBlocked()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51929",
            "ab-replace@nt51929-ab-merge-512k@ic-count2-through8", 2);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            new IcRuleCompileRequest([], [], [])), IcFileErrorCode.MissingFact);

        Assert.Contains("verified reference bytes", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    private static IcRuleSelection Common(IcRuleCatalog catalog)
    {
        return IcRuleBankTestSupport.Select(catalog, "NT51929", "nt51929-ab-merge@nt51929-ab-merge-512k");
    }
}
