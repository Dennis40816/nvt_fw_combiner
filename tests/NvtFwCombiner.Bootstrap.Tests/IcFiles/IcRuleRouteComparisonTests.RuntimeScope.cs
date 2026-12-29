// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains the exclusions and complete definition pin authority of runtime admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {

        /// <summary>Compilation validates the semantic tree digest independently of source identity equality.</summary>
        [Fact]
        public void RuntimeTreeBindingMustMatchTheCompiledTree()
        {
            CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.AbMerge, "selector-free", "nt51919-ab-merge-512k");
            CanonicalCapabilityCompilationContract baseline = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            CanonicalCompiledRoute product = Comparison.Products.DynamicSource.Compilation
                .CompileMapBoundPublication(identity, null, [], null, null, null, declarationOnly: true).Require();
            IcTreeSourceIdentity tree =
                product.Composition.V2Details.Provenance.IcIdentity!.Receipt.Tree;
            CanonicalCapabilityCompilationContract right = baseline.WithRuntimeSourceTree(tree);
            right.ValidateCompilation(identity, product.Composition, product.MetadataPlan, null);
            CanonicalCapabilityCompilationContract wrong = baseline.WithRuntimeSourceTree(
                new IcTreeSourceIdentity(new string('0', 64), tree.FileCount, tree.SchemaVersion)) with
            { IcSourceTree = tree };
            ArgumentException refusal = Assert.Throws<ArgumentException>(() =>
                wrong.ValidateCompilation(identity, product.Composition, product.MetadataPlan, null));
            Assert.Contains("Compiled semantic bindings", refusal.Message, StringComparison.Ordinal);
        }

        /// <summary>A policy row from another route cannot issue verified definition authority.</summary>
        [Fact]
        public void DefinitionPinRefusesAnotherPolicyRoute()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();
            CanonicalCapabilityPolicyRoute other = Comparison.Products.Policy.Routes.First(row => row.Identity != identity);
            _ = Assert.Throws<InvalidDataException>(() => publication.VerifyDefinitionPin(other));
        }
    }
}
