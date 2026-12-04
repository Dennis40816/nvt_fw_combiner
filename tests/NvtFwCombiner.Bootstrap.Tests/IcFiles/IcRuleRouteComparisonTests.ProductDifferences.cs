// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates diagnostic bank mappings from product admission and preserves published processor reasons.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Enumerates every ordinary CtrlRAM publication, including every IC and reference extent.</summary>
    public static TheoryData<string> CtrlRamProcessorReasonRoutes()
    {
        TheoryData<string> rows = [];
        foreach (IcPublishedRoute route in IcRuleRouteComparisonFixture.LoadCatalog().PublishedRoutes.Where(static route =>
            route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && route.Profiles.Length == 1))
        {
            rows.Add(route.RouteId);
        }
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>The compiled reason comes from the same declared operation trace as other published operations.</summary>
        [Theory]
        [MemberData(nameof(CtrlRamProcessorReasonRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CtrlRamProcessorReasonsMatchV2(string routeId)
        {
            ArgumentNullException.ThrowIfNull(routeId);
            IcPublishedRoute row = Assert.Single(Comparison.Products.Catalog.PublishedRoutes, route => route.RouteId == routeId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == routeId).Identity;
            IcRuleInventoryRoute inventory = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), route => route.RouteId == routeId);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
            CanonicalCtrlRamDefinition definition = Comparison.Products.FindCtrlRamDefinition(identity)
                ?? throw new InvalidDataException("No exact CtrlRAM definition.");
            CompositionProfileDefinition profile = Assert.Single(BuiltInV2BundleRegistry.GetSelectedBundleEvidence(
                definition.Route.BundleId).Catalog.Profiles, entry => entry.Profile.ProfileId == definition.Route.ProfileId).Profile;
            CompositionOperationDefinition expected = Assert.Single(profile.Operations);

            IcRuleRouteComparisonResult result = Comparison.CompareCtrlRam(Comparison.Products.Catalog, identity, inventory, selection,
                fullSources: true, assertCompiled: (_, compiled) =>
                {
                    CompositionOperation processor = Assert.Single(compiled.Plan.OrderedOperations,
                        static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
                    Assert.Equal(expected.Reason, processor.Reason);
                });

            Assert.Equal("PASS", result.Status);
        }

        /// <summary>Bank-local runtime facts retain the trace of the exact selected CtrlRAM parent.</summary>
        [Fact]
        public void CtrlRamProcessorTraceRetainsRuntimeBankFacts()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route =>
                route.Publication.Axes.IcId == "NT51928" &&
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(Assert.Single(row.Profiles).StaticTrace);

            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, "NT51928", declaration.BindingId,
                declaration.Facts.SetItem("setting.banks", IcFactValue.String("b")))).Value;

            Assert.Equal(Assert.Single(trace.Operations).Reason, Assert.Single(selection.Plan.Steps).Reason);
        }

        /// <summary>Extra runtime facts cannot bypass the trace owner's exact operation membership check.</summary>
        [Fact]
        public void CtrlRamProcessorTraceRejectsMissingOperationWithRuntimeBankFacts()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route =>
                route.Publication.Axes.IcId == "NT51928" &&
                route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            IcPublishedProfile profile = Assert.Single(row.Profiles);
            IcPublishedStaticTrace trace = Assert.IsType<IcPublishedStaticTrace>(profile.StaticTrace);
            IcPublishedRoute changed = row with { Profiles = [profile with { StaticTrace = trace with { Operations = [] } }] };
            IcRuleCatalog catalog = Comparison.Products.Catalog with
            {
                PublishedRoutes = Comparison.Products.Catalog.PublishedRoutes.SetItem(Comparison.Products.Catalog.PublishedRoutes.IndexOf(row), changed),
            };

            IcFileResult<IcRuleSelection> result = IcRuleSelector.Select(catalog, "NT51928", declaration.BindingId,
                declaration.Facts.SetItem("setting.banks", IcFactValue.String("b")));

            IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(result).Error;
            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("StaticTrace.Operations", error.Subject);
        }

        /// <summary>A diagnostic two-byte slice of a full source fails the unchanged proof on both sources.</summary>
        [Theory]
        [InlineData("NT51950", "1-ic")]
        [InlineData("NT51950", "2-ic")]
        [InlineData("NT51951", "1-ic")]
        [InlineData("NT51951", "2-ic")]
        public void PartialBankDiagnosticMappingsFailBothRuntimeProofs(string ic, string variant)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(variant);
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection(ic, variant);
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            V2RuntimeReferenceBankReplaceRequest[] requests = BankSelectionSourceRequests(prepared, request);
            CompiledComposition baseline = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require()
                .Compile(requests).Require();
            CompiledComposition actual = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require()
                .Compile(requests).Require();
            Dictionary<string, LegacyCombinerPostbuildCommandPlan> plans = Comparison.BankPostbuildPlans(identity, request);

            ArgumentException expectedRefusal = Assert.Throws<ArgumentException>(() =>
                RuntimeReferenceCompilationProof.CreateBankReplace(baseline, plans));
            ArgumentException actualRefusal = Assert.Throws<ArgumentException>(() =>
                RuntimeReferenceCompilationProof.CreateBankReplace(actual, plans));

            Assert.Contains("exact planner-owned postbuild authority", expectedRefusal.Message, StringComparison.Ordinal);
            Assert.Equal(expectedRefusal.Message, actualRefusal.Message);
            Assert.All(prepared.Banks, bank =>
            {
                CompositionOperation mapping = Assert.Single(bank.LocalComposition.Plan.OrderedOperations,
                    static operation => operation.Kind == CompositionOperationKind.ReplaceRange);
                AddressSpace source = Assert.Single(bank.LocalComposition.Plan.AddressSpaces,
                    space => space.AddressSpaceId == mapping.SourceSpaceId);
                Assert.True(mapping.SourceRange!.Value.Length < source.Length);
                ExternalProcessorInvocation invocation = Assert.Single(bank.LocalComposition.Plan.OrderedOperations,
                    static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor).ExternalProcessorInvocation!;
                Assert.Contains(mapping.TargetRange, invocation.AllowedWriteRanges);
            });
        }
    }

    private V2RuntimeReferenceBankReplaceRequest[] CompleteBankAdmissionRequests(
        V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, CapabilityRouteIdentity identity)
    {
        LegacyCombinerPostbuildCommandPlan command = BankPostbuildPlans(identity, request).Values.First();
        (V2ExplicitMappingInputBinding[] bindings, ExplicitMapping[] mappings,
            V2RuntimeReferenceReplacePostbuildPolicy? placement) = IcRuleRouteComparisonFixture.CreateFullSourceInputs(
            identity.IcId, prepared.Banks[0].Reference.Bytes.ToArray(), command, 0, command.Branch);
        V2RuntimeReferenceReplaceCompileRequest replace = new(bindings, mappings, postbuildPolicy: placement,
            postbuildWriteRangeSections: request.Banks[0].Processor.WriteSections, processorProtocolPlan: command.ProtocolPlan);
        return [.. request.Banks.Select(bank => new V2RuntimeReferenceBankReplaceRequest(bank.BankInstanceId, replace))];
    }
}
