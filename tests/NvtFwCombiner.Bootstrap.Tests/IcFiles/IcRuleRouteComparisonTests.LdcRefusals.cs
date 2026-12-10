// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the public V2 refusal for AB selections outside the published static trace.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private bool AssertUnpublishedAbLdcRefusal(string layout, bool includeLdc, bool includeDp = true)
    {
        if (layout != LdcAbLayout || !includeLdc)
        {
            return false;
        }

        (IcRuleCatalog catalog, IcRuleSelection seed) = EnvelopeSelection("NT51951", layout);
        System.Collections.Immutable.ImmutableDictionary<string, IcFactValue> facts =
            seed.Facts.SetItem("ldc-input", IcFactValue.String("selected"));
        facts = includeDp ? facts : facts.Remove("dp-ab-input");
        IcFileError selectionError = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
            IcRuleSelector.Select(catalog, "NT51951", seed.Binding.Id, facts)).Error;
        Assert.Equal(IcFileErrorCode.MissingFact, selectionError.Code);
        Assert.Equal("StaticTrace.Validations", selectionError.Subject);
        AssertPublicAbLdcRefusal(includeDp);
        return true;
    }

    private void AssertPublicAbLdcRefusal(bool includeDp = true)
    {
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
        string[] slots = includeDp ? ["dp-ab-input", "tp-a-input", "tp-b-input", "ldc-input"]
            : ["tp-a-input", "tp-b-input", "ldc-input"];
        BuiltInV2DynamicCompilationAdapter v2 = new();
        v2.Compile(identity, 0x100000, [], slots,
            out CompiledComposition? expected, out _, out IReadOnlyList<CompositionIssue> expectedIssues);

        Assert.Null(expected);
        CompositionIssue issue = Assert.Single(expectedIssues);
        Assert.Equal("profile.v2.plan.input-selection-invalid", issue.Code);
        Assert.Equal("Input selection names unknown slot 'ldc-input'.", issue.Message);
        Assert.Equal("ldc-input", issue.OperationId);

        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            compiler.CompileMapBoundPublication(identity, 0x100000, [], slots, null, null)).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, refusal.CompilationIssues, "Ldc.Public.Issues"));
    }
}
