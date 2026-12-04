// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks publication variants against complete runtime source tuples.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private string[] ExpectedBankVariantBindings(CapabilityRouteIdentity identity)
    {
        HashSet<string> variants = new(StringComparer.Ordinal);
        foreach (IcRuleSelection selection in BankPublicationSelections(identity))
        {
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request,
                ImmutableArray<PlanDifference> commands) = PrepareCanonicalBankComparison(
                    products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            V2RuntimeReferenceBankReplaceRequest[] requests = CompleteBankAdmissionRequests(prepared, request, identity);
            CompiledComposition composition = products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require()
                .Compile(requests).Require();
            RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(
                composition, BankPostbuildPlans(identity, request));
            IReadOnlyList<string> tuple = proof.ValidateAndGetSemanticBindings(composition);
            string definition = Assert.Single(tuple, static binding => binding.StartsWith("bank-definition:", StringComparison.Ordinal));

            Assert.Empty(commands);
            Assert.Equal(3, tuple.Count);
            _ = Assert.Single(tuple, static binding => binding.StartsWith("postbuild-plan:", StringComparison.Ordinal));
            _ = Assert.Single(tuple, static binding => binding.StartsWith("postbuild-selector:", StringComparison.Ordinal));
            variants.UnionWith(tuple.Select(binding => "bank-variant:" + definition["bank-definition:".Length..] + ":" + binding));
        }
        Assert.NotEmpty(variants);
        return [.. variants.Order(StringComparer.Ordinal)];
    }
}
