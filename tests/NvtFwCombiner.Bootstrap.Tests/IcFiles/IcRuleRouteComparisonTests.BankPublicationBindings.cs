// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks exact single-definition bank bindings for each source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Distinct definition hashes compare equal only when each binding matches its own authority.</summary>
        [Fact]
        public void BankPublicationBindingsAllowDistinctSourceOwnedDefinitions()
        {
            (CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic) = BankPublicationContracts();

            Assert.NotEqual(v2.TrustedDefinitionSha256, ic.TrustedDefinitionSha256);
            AssertSourceOwnedBankPublicationBindings(v2, ic);
        }

        /// <summary>Each source must bind its own exact definition hash.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BankPublicationBindingsRejectForeignDefinitionHash(bool changeIc)
        {
            (CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic) = BankPublicationContracts();
            CanonicalCapabilityCompilationContract original = changeIc ? ic : v2;
            CanonicalCapabilityCompilationContract changed = WithBankPublicationBindings(original,
                [.. original.SemanticBindingIds.Select(binding => binding.StartsWith("bank-definition:", StringComparison.Ordinal)
                    ? "bank-definition:" + (changeIc ? v2 : ic).TrustedDefinitionSha256 : binding)]);

            _ = Assert.ThrowsAny<XunitException>(() => AssertSourceOwnedBankPublicationBindings(
                changeIc ? v2 : changed, changeIc ? changed : ic));
        }

        /// <summary>All non-identity bindings still participate in the existing publication comparison.</summary>
        [Theory]
        [InlineData("postbuild-selector:")]
        [InlineData("postbuild-plan:")]
        [InlineData("runtime-source-tree:")]
        [InlineData("bank-variant:")]
        public void BankPublicationBindingsRejectChangedSemanticBinding(string prefix)
        {
            ArgumentNullException.ThrowIfNull(prefix);
            (CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic) = BankPublicationContracts();
            CanonicalCapabilityCompilationContract changed = WithBankPublicationBindings(ic,
                [.. ic.SemanticBindingIds.Select(binding => binding.StartsWith(prefix, StringComparison.Ordinal)
                    ? binding + "-changed" : binding)]);

            _ = Assert.ThrowsAny<XunitException>(() => AssertSourceOwnedBankPublicationBindings(v2, changed));
        }

        /// <summary>Missing or additional tuple bindings cannot pass an exact source-owned comparison.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BankPublicationBindingsRejectMissingOrAdditionalVariant(bool addBinding)
        {
            (CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic) = BankPublicationContracts();
            string variant = "bank-variant:" + ic.TrustedDefinitionSha256 + ":postbuild-selector:single";
            string[] bindings = addBinding
                ? [.. ic.SemanticBindingIds, variant + "-additional"]
                : [.. ic.SemanticBindingIds.Where(binding => binding != variant)];
            CanonicalCapabilityCompilationContract changed = WithBankPublicationBindings(ic, bindings);

            _ = Assert.ThrowsAny<XunitException>(() => AssertSourceOwnedBankPublicationBindings(v2, changed));
        }
    }

    internal static void AssertSourceOwnedBankPublicationBindings(
        CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic)
    {
        string v2Definition = "bank-definition:" + v2.TrustedDefinitionSha256;
        string icDefinition = "bank-definition:" + ic.TrustedDefinitionSha256;
        string plan = Assert.Single(v2.SemanticBindingIds,
            static binding => binding.StartsWith("postbuild-plan:", StringComparison.Ordinal));
        string selector = Assert.Single(v2.SemanticBindingIds,
            static binding => binding.StartsWith("postbuild-selector:", StringComparison.Ordinal));
        string treeBinding = CanonicalCapabilityCompilationContract.RuntimeSourceTreeBinding(
            Assert.IsType<IcTreeSourceIdentity>(ic.IcSourceTree));
        string variantPrefix = "bank-variant:" + ic.TrustedDefinitionSha256 + ":";
        string[] expectedV2 = [v2Definition, plan, selector];
        string[] expectedIc = [icDefinition, variantPrefix + icDefinition, variantPrefix + plan,
            variantPrefix + selector, plan, selector, treeBinding];
        Assert.Equal(expectedV2, v2.SemanticBindingIds);
        Assert.Equal(expectedIc, ic.SemanticBindingIds);
    }

    private static (CanonicalCapabilityCompilationContract V2, CanonicalCapabilityCompilationContract Ic) BankPublicationContracts()
    {
        string v2Hash = new('1', 64);
        string icHash = new('2', 64);
        CanonicalCapabilityCompilationContract v2 = new("bank", "1.0.0", v2Hash, ["map"],
            CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId,
            ["bank-definition:" + v2Hash, "postbuild-selector:single", "postbuild-plan:reviewed"]);
        CanonicalCapabilityCompilationContract ic = new CanonicalCapabilityCompilationContract("bank", "1.0.0", icHash, ["map"],
            CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId,
            ["bank-definition:" + icHash, "postbuild-selector:single", "postbuild-plan:reviewed"])
            .WithBankDefinitions(ImmutableDictionary<string, ImmutableArray<string>>.Empty.Add(icHash,
                ["bank-definition:" + icHash, "postbuild-selector:single", "postbuild-plan:reviewed"]))
            .WithRuntimeSourceTree(new IcTreeSourceIdentity(new string('3', 64), 1, 1));
        return (v2, ic);
    }

    private static CanonicalCapabilityCompilationContract WithBankPublicationBindings(
        CanonicalCapabilityCompilationContract original, string[] bindings)
    {
        return original.WithSemanticBindings(bindings);
    }
}
