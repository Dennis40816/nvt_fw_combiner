// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks exact source-owned bank hashes before applying publication identity allowances.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Distinct definition hashes compare equal only when each binding matches its own authority.</summary>
    [Fact]
    public void BankPublicationBindingsAllowDistinctSourceOwnedDefinitions()
    {
        (CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic) = BankPublicationContracts();

        Assert.NotEqual(v2.TrustedDefinitionSha256, ic.TrustedDefinitionSha256);
        AssertSourceOwnedBankPublicationBindings(v2, ic);
    }

    /// <summary>Normalizing source identities cannot conceal either source's incorrect definition binding.</summary>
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
    public void BankPublicationBindingsRejectChangedSemanticBinding(string prefix)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        (CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic) = BankPublicationContracts();
        CanonicalCapabilityCompilationContract changed = WithBankPublicationBindings(ic,
            [.. ic.SemanticBindingIds.Select(binding => binding.StartsWith(prefix, StringComparison.Ordinal)
                ? binding + "-changed" : binding)]);

        _ = Assert.ThrowsAny<XunitException>(() => AssertSourceOwnedBankPublicationBindings(v2, changed));
    }

    internal static void AssertSourceOwnedBankPublicationBindings(
        CanonicalCapabilityCompilationContract v2, CanonicalCapabilityCompilationContract ic)
    {
        Assert.Equal("bank-definition:" + v2.TrustedDefinitionSha256,
            Assert.Single(v2.SemanticBindingIds, static binding => binding.StartsWith("bank-definition:", StringComparison.Ordinal)));
        Assert.Equal("bank-definition:" + ic.TrustedDefinitionSha256,
            Assert.Single(ic.SemanticBindingIds, static binding => binding.StartsWith("bank-definition:", StringComparison.Ordinal)));
        string treeBinding = CanonicalCapabilityCompilationContract.RuntimeSourceTreeBinding(
            Assert.IsType<IcTreeSourceIdentity>(ic.IcSourceTree));
        Assert.Equal(NormalizePublicationBindings([.. v2.SemanticBindingIds, treeBinding]),
            NormalizePublicationBindings(ic.SemanticBindingIds));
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
            .WithRuntimeSourceTree(new IcTreeSourceIdentity(new string('3', 64), 1, 1));
        return (v2, ic);
    }

    private static CanonicalCapabilityCompilationContract WithBankPublicationBindings(
        CanonicalCapabilityCompilationContract original, string[] bindings)
    {
        return new CanonicalCapabilityCompilationContract(original.ProfileId, original.ProfileVersion,
            original.TrustedDefinitionSha256, original.AllowedMapVariantIds, original.CompilerSemanticId, bindings)
        {
            IcSourceTree = original.IcSourceTree,
        };
    }
}
