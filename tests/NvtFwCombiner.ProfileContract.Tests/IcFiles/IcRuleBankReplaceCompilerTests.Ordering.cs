// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Preserves bank-local mapping sequences through the shared outer assembly.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>Either bank retains its caller sequence locally without changing the assembled execution plan.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BankLocalMappingSequenceSurvivesBeforeOuterAssembly(int bankIndex)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = Selection(catalog);
        IcBankReplaceCompileRequest request = Request(catalog, selection);
        IcCompiledRulePlan original = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));
        IcBankReplaceRequest bank = request.Banks[bankIndex];
        ExplicitMapping template = Assert.Single(bank.Mappings);
        ExplicitMapping mapping = new(template.MappingId, 100, template.OperationKind, template.SourceBindingId,
            template.SourceRange, template.TargetSpaceId, template.TargetRange, template.OverlapPolicy,
            template.Alignment, template.Reason, template.TargetRegionId, template.Provenance);
        bank = bank with { Mappings = [mapping] };
        request = request with { Banks = request.Banks.SetItem(bankIndex, bank) };
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, bank.BankInstanceId, request.Topology);
        IcRuleCompileRequest localRequest = IcRuleCompiler.CreateBankLocalRequest(selection, local, request, bank,
            local.Layout.Size.Length!.Value);

        IcCompiledRulePlan compiledLocal = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, local, localRequest));
        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        Assert.Equal(mapping.Sequence, Assert.Single(compiledLocal.Plan.OrderedOperations,
            operation => operation.OperationId == mapping.MappingId).Sequence);
        Assert.Equal(CompositionOperationKind.RunExternalProcessor, compiledLocal.Plan.OrderedOperations[^1].Kind);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(original.Plan), CompiledComposition.FingerprintRulePlan(compiled.Plan));
    }
}
