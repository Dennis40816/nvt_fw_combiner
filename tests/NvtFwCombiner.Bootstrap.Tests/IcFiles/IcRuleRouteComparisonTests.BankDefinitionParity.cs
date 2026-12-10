// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Publication and runtime share canonical region identities without weakening exact bank definitions.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>An aliased physical region contributes the same identity to publication and runtime hashes.</summary>
        [Fact]
        public void AliasedBankRegionHasEqualPublicationAndRuntimeDefinitionHashes()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51919", "2-8-ic");
            (CompiledComposition _, CompiledComposition actual) = Comparison.CompileBankIdentityComparison();
            IcReferenceBankCompilationContext bank = Assert.IsType<IcReferenceBankCompilationContext>(
                Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context).BankReference);
            IcPhysicalMapCompilationContext local = Assert.IsType<IcPhysicalMapCompilationContext>(
                bank.Banks[0].LocalComposition.V2Details.Provenance.Context);
            CanonicalDynamicRoute publication = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require();

            Assert.Equal("gap-prefix-0000", rule.Ic.IdentityAliases["gap-prefix-offset0000"]);
            _ = Assert.Single(local.Geometry.Regions, static region => region.RegionId == "gap-prefix-0000");
            Assert.DoesNotContain(local.Geometry.Regions, static region => region.RegionId == "gap-prefix-offset0000");
            Assert.Equal(publication.CompilationContract.TrustedDefinitionSha256, bank.DefinitionContentHash);
        }

        /// <summary>Canonicalizing aliases cannot hide a real region identity, ownership or half-open range change.</summary>
        [Theory]
        [InlineData("region")]
        [InlineData("owner")]
        [InlineData("range")]
        public void BankDefinitionStillRefusesChangedRegionFacts(string changedFact)
        {
            ArgumentNullException.ThrowIfNull(changedFact);
            (CompiledComposition _, CompiledComposition actual) = Comparison.CompileBankIdentityComparison();
            IcReferenceBankCompilationContext bank = Assert.IsType<IcReferenceBankCompilationContext>(
                Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context).BankReference);
            Assert.Equal(2, bank.Banks.Count);
            CompiledReferenceBank original = bank.Banks[1];
            CompiledComposition local = original.LocalComposition;
            V2CompiledCompositionDetails details = local.V2Details;
            IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(details.Provenance.Context);
            IcCompilationIdentity identity = Assert.IsType<IcCompilationIdentity>(context.IcIdentity);
            FirmwareRegion region = Assert.Single(context.Geometry.Regions, static region => region.RegionId == "gap-prefix-0000");
            FirmwareRegion changedRegion = new(changedFact == "region" ? "changed-gap-prefix" : region.RegionId, region.ParentRegionId,
                changedFact == "owner" ? FirmwareRegionOwner.Reserved : region.Owner,
                changedFact == "owner" ? FirmwareRegionKind.Reserved : region.Kind,
                changedFact == "range" ? new ByteRange(region.Range.Start, checked(region.Range.Length - 1)) : region.Range,
                region.WriteConstraint, region.Alignment);
            FirmwareRegion[] tail = changedFact == "range"
                ? [new FirmwareRegion("changed-gap-tail", region.ParentRegionId, region.Owner, region.Kind,
                    new ByteRange(changedRegion.Range.EndExclusive, 1), region.WriteConstraint)] : [];
            FirmwareMapGeometry geometry = new(context.Geometry.AddressSpaceId, context.CapacityBytes,
                [.. context.Geometry.Regions.Select(item => item == region ? changedRegion : item), .. tail]);
            IcPhysicalMapCompilationContext changedContext = new(identity, context.ModeId, context.MapId, geometry, context.Banks,
                context.TopologySelection, context.SourceEnvelope, context.AllowsConditionalProcessor, context.ProcessorWriteViewIds,
                topologyRequirement: context.TopologyRequirement, nvtEndFlagResolution: context.NvtEndFlagResolution);
            V2CompilationProvenance provenance = new(identity, changedContext, details.Provenance.Promotion,
                details.Provenance.ProfileEvidenceRefs, details.Provenance.ValidationRequirements, details.Provenance.RequiredCapabilities);
            V2CompiledCompositionDetails changedDetails = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
                details.CompositionKind, provenance, details.InputContract,
                IcContractProjector.RetainCanonicalRegions(details.RegionAccessContract, geometry), details.OutputNamingRequirement,
                details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab);
            CompiledComposition changed = CompiledComposition.CreateV2(local.Plan, changedDetails);
            CompiledReferenceBank changedBank = new(original.BankId, original.WorkspaceId, original.OutputRange, original.Reference, changed);

            string changedHash = CompiledComposition.CalculateIcBankDefinitionFingerprint(bank.Identity, bank.LayoutComposition,
                changed, bank.LocalBankRange, bank.FinalizationKind);
            ArgumentException refusal = Assert.Throws<ArgumentException>(() => new IcReferenceBankCompilationContext(bank.Identity,
                bank.LayoutComposition, bank.Reference, bank.CheckedPlan, [bank.Banks[0], changedBank], bank.LocalBankRange, bank.FinalizationKind));

            Assert.NotEqual(bank.DefinitionContentHash, changedHash);
            Assert.Equal("Every bank must retain the same exact local definition.", refusal.Message);
        }
    }
}
