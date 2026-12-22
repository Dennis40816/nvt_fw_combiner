// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>IC lowering carries the provenance already owned by each explicit mapping.</summary>
public sealed partial class IcRuleCompilerTests
{
    /// <summary>Runtime and saved-rule origins survive lowering without affecting the built-in processor origin.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RuntimeMappingRetainsDeclaredProvenance(bool savedRule)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection) = FullFlash();
        ExplicitMapping template = NormalMapping(selection, new ByteRange(0, 4), "synthetic-mapping");
        OperationProvenance provenance = savedRule
            ? OperationProvenance.SavedRule("synthetic-rule", "1.0.0")
            : template.Provenance;
        ExplicitMapping mapping = new(template.MappingId, template.Sequence, template.OperationKind,
            template.SourceBindingId, template.SourceRange, template.TargetSpaceId, template.TargetRange,
            template.OverlapPolicy, template.Alignment, template.Reason, template.TargetRegionId, provenance);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, [mapping])));

        CompositionOperation replacement = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.ReplaceRange);
        CompositionOperation processor = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        Assert.Same(provenance, replacement.Provenance);
        Assert.Same(OperationProvenance.BuiltInProfile, processor.Provenance);
    }
}
