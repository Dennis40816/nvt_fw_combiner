// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks fail-closed IC projection without any product-compiler input.</summary>
public sealed class IcContractProjectionProjectorTests
{
    /// <summary>General source policy reuses the neutral lowering owner while source identity remains missing.</summary>
    [Fact]
    public void GeneralInputProjectionRetainsPolicyWithoutInventingSourceIdentity()
    {
        (IcRuleSelection selection, IcCompiledRulePlan compiled) = General();

        IcContractProjection projected = IcContractProjector.Project(selection, compiled);

        CompiledInputContract inputs = Assert.IsType<IcFileResult<CompiledInputContract>.Success>(projected.InputContract).Value;
        CompiledInputSlotRequirement slot = Assert.Single(inputs.Slots);
        Assert.Equal("source", slot.SlotId);
        Assert.True(slot.Required);
        Assert.Equal(CompiledInputSlotCardinality.OneOrMore, slot.Cardinality);
        Assert.Equal(new CompiledBoundedInputLengthRequirement(1, int.MaxValue), slot.LengthRequirement);
        Assert.Contains(projected.MissingFacts, static issue => issue.Subject == "Provenance.Identity");
    }

    /// <summary>Unknown context purposes are typed rejections rather than resolved-map defaults.</summary>
    [Fact]
    public void UnknownPlanDoesNotAcquireAContext()
    {
        (IcRuleSelection selection, IcCompiledRulePlan compiled) = General();
        selection = selection with { Plan = selection.Plan with { Kind = "unsupported" } };

        IcContractProjection projected = IcContractProjector.Project(selection, compiled);

        IcFileError error = Assert.IsType<IcFileResult<CompositionContextFacts>.Failure>(projected.Context).Error;
        Assert.Equal(IcFileErrorCode.UnsupportedPlan, error.Code);
        Assert.Equal("Context.Kind", error.Subject);
    }

    /// <summary>A compiled naming result cannot replace the selected rule's naming declaration.</summary>
    [Fact]
    public void MismatchedCompiledNamingIsRejected()
    {
        (IcRuleSelection selection, IcCompiledRulePlan compiled) = General();
        compiled = compiled with { Naming = new IcNaming("other", "other.bin", false, []) };

        IcContractProjection projected = IcContractProjector.Project(selection, compiled);

        IcFileError error = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Failure>(projected.OutputNamingRequirement).Error;
        Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
        Assert.Equal("OutputNamingRequirement", error.Subject);
    }

    /// <summary>General's typed IC fact cannot silently become an unspecified legacy token.</summary>
    [Fact]
    public void DynamicNamingRequiresExplicitTokenAuthority()
    {
        (IcRuleSelection selection, IcCompiledRulePlan compiled) = General();

        IcContractProjection projected = IcContractProjector.Project(selection, compiled);

        IcFileError error = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Failure>(projected.OutputNamingRequirement).Error;
        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("OutputNamingRequirement.TokenRequirements[ic].SourceKind", error.Subject);
    }

    /// <summary>Static naming remains a complete Domain contract with unchanged override semantics.</summary>
    [Fact]
    public void StaticNamingUsesTheExistingDomainContract()
    {
        (IcRuleSelection selection, IcCompiledRulePlan compiled) = General();
        IcNaming naming = new("literal", "literal.bin", true, []);
        selection = selection with { Naming = naming };
        compiled = compiled with { Naming = naming };

        IcContractProjection projected = IcContractProjector.Project(selection, compiled);

        CompiledOutputNamingRequirement actual = Assert.IsType<IcFileResult<CompiledOutputNamingRequirement>.Success>(
            projected.OutputNamingRequirement).Value;
        CompiledOutputNamingRequirement expected = new("literal.bin", false, CompiledOutputInvalidCharacterPolicy.Reject, []);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "OutputNamingRequirement"));
    }

    private static (IcRuleSelection Selection, IcCompiledRulePlan Compiled) General()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleInventoryRoute route = IcRuleRouteComparisonFixture.LoadRoutes().First(static route => route.Workflow == ExperienceIds.GeneralMerge);
        IcRuleInventorySelection inventory = route.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
        ExplicitMapping mapping = new("mapping", 1, ExplicitMappingOperationKind.CopyRange,
            "source-1", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 2),
            OverlapPolicy.Reject, 1, "Synthetic contract projection");
        IcRuleCompileRequest request = new([new IcResolvedInput("source-1", "source", 2)], [mapping], []);
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, selection, request)).Value;
        return (selection, compiled);
    }
}
