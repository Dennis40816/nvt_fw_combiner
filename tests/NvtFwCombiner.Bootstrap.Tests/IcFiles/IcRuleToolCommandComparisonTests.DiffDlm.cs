// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks every affected count declaration against the product's resolved DiffDLM commands.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>Active scatter records and the independent NF block match without changing preservation masks.</summary>
    [Theory]
    [MemberData(nameof(CascadeCounts))]
    public void DeclaredScatterAndIndependentNfMatchProductCommands(string ic, string binding, int count)
    {
        (IcRuleCatalog _, IcRuleSelection rule, IcExternalInvocation declaration,
            LegacyCombinerPostbuildCommandPlan command) = ResolveCascade(ic, binding, count);

        // The postbuild envelope's cascadeCommands and LegacyCombinerDiffDlmPolicy.Expand own
        // normal, count-1 diff-record-N, vn, nf, header-copy, then header-copy-final.
        // diff-write-N is the rule's name for the same ordered source/target transfer.
        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            rule.Layout, declaration, command.Commands, command.Profile.ProcessorId);

        Assert.Empty(differences);
        Assert.Empty(declaration.Pre);
        Assert.Empty(declaration.Artifacts);
    }
}
