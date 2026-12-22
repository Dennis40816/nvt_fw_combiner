// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares public AB layouts and exact bank admission independently of external tool execution.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {

        /// <summary>Swapping the same postbuild bindings between definitions changes the capability pin.</summary>
        [Fact]
        public void AbBankDefinitionPinBindsEachPostbuildTuple()
        {
            string first = new('1', 64);
            string second = new('2', 64);
            CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.CtrlRamReplace, "1-ic", "nt51950-ab-merge-512k");
            CanonicalCapabilityCompilationContract original = new("bank", "1.0.0", first, [identity.MapVariant],
                CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId);
            ImmutableDictionary<string, ImmutableArray<string>> declarations = ImmutableDictionary<string, ImmutableArray<string>>.Empty
                .Add(first, ["bank-definition:" + first, "postbuild-plan:first"])
                .Add(second, ["bank-definition:" + second, "postbuild-plan:second"]);
            ImmutableDictionary<string, ImmutableArray<string>> swapped = declarations
                .SetItem(first, ["bank-definition:" + first, "postbuild-plan:second"])
                .SetItem(second, ["bank-definition:" + second, "postbuild-plan:first"]);
            CanonicalCapabilityCompilationContract expected = original.WithBankDefinitions(declarations);
            CanonicalCapabilityCompilationContract changed = original.WithBankDefinitions(swapped);

            Assert.NotEqual(
                CapabilityDefinitionFingerprint.Compute(identity, expected.ProfileId, expected.ProfileVersion,
                    expected.TrustedDefinitionSha256, expected.AllowedMapVariantIds, expected.CompilerSemanticId, expected.SemanticBindingIds),
                CapabilityDefinitionFingerprint.Compute(identity, changed.ProfileId, changed.ProfileVersion,
                    changed.TrustedDefinitionSha256, changed.AllowedMapVariantIds, changed.CompilerSemanticId, changed.SemanticBindingIds));
        }
    }
}
