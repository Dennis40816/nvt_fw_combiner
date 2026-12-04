// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares V2 and IC contracts using exact source-owned identity substitutions.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private void AssertInspectionContractParity(CapabilityRouteIdentity identity,
        CanonicalCapabilityCompilationContract baseline, CanonicalCapabilityCompilationContract actual)
    {
        CanonicalDynamicRoute v2Source = products.LoadDynamicPublication(identity);
        CanonicalDynamicRoute icSource = products.DynamicSource.ReadDynamicRoute(identity).Require();
        Dictionary<string, string> substitutions = new(StringComparer.Ordinal);
        List<string> additions =
        [
            CanonicalCapabilityCompilationContract.RuntimeSourceTreeBinding(
                Assert.IsType<IcTreeSourceIdentity>(icSource.CompilationContract.IcSourceTree)),
        ];
        if (v2Source.MemoryLayoutContext is { } memory)
        {
            substitutions.Add("memory-layout-context-bundle:" + memory.TrustedDefinitionSha256,
                "memory-layout-context-bundle:" + Assert.IsType<MemoryLayoutContextMap>(
                    icSource.MemoryLayoutContext).TrustedDefinitionSha256);
        }
        if (v2Source.CompilationContract.CompilerSemanticId == CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId)
        {
            substitutions.Add("bank-definition:" + v2Source.CompilationContract.TrustedDefinitionSha256,
                "bank-definition:" + icSource.CompilationContract.TrustedDefinitionSha256);
            additions.AddRange(products.GetOrCompile("inspection-bank-variant-bindings", identity,
                () => ExpectedBankVariantBindings(identity)));
        }
        else
        {
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(products.FindCtrlRamDefinition(identity));
            if (definition.Route.ReportMetadataPlan.SourceIdentity is { } report)
            {
                // ForIcSource binds report counterparts to their captured IC unit, just like other metadata plans.
                substitutions.Add("report-metadata-bundle:" + report.TrustedDefinitionSha256,
                    "report-metadata-bundle:" + products.LoadIcUnitHash(identity.IcId));
            }
        }

        // Translate only complete values proven by their source owners. Every other binding remains exact.
        string[] bindings = [.. baseline.SemanticBindingIds.Select(binding => substitutions.GetValueOrDefault(binding, binding)), .. additions];
        string[] unoffered = [.. baseline.SemanticBindingIds.Except(baseline.OfferedSelectionGroupMemberSlotIds, StringComparer.Ordinal)
            .Select(binding => substitutions.GetValueOrDefault(binding, binding))];
        CanonicalCapabilityCompilationContract translated = new(baseline.ProfileId, baseline.ProfileVersion,
            icSource.CompilationContract.TrustedDefinitionSha256, baseline.AllowedMapVariantIds, baseline.CompilerSemanticId,
            bindings, baseline.AllowsLogicalOutput, baseline.DeclaredLogicalFamilyId, unoffered)
        {
            IcSourceTree = icSource.CompilationContract.IcSourceTree,
        };
        Assert.Empty(IcContractStructuralComparer.AllDifferences(translated, actual, "Inspection.CompilationContract.Parity"));
    }
}
