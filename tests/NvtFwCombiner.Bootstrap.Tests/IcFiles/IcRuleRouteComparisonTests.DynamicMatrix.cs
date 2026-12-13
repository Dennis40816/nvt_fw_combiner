// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>All canonical dynamic forms exercise complete source materialization using the existing request builders.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Retains every canonical selection rather than sampling one route per IC.</summary>
    public static TheoryData<string, int> CanonicalDynamicCompositionSelections()
    {
        TheoryData<string, int> cases = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
            route.Workflow.StartsWith(ExperienceIds.CtrlRamReplace, StringComparison.Ordinal) ||
            route.Workflow is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace))
        {
            for (int index = 0; index < route.Selections.Length; index++)
            {
                cases.Add(route.RouteId, index);
            }
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>A refusal or any non-identity difference is an explicit failing route-and-field finding.</summary>
        [Theory]
        [MemberData(nameof(CanonicalDynamicCompositionSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void EveryCanonicalDynamicSelectionMatchesCompleteComposition(string routeId, int selectionIndex)
        {
            IcRuleInventoryRoute route = IcRuleRouteComparisonFixture.LoadRoutes().First(route => route.RouteId == routeId);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == routeId).Identity;

            IcRuleRouteComparisonResult result = Comparison.CompareSelection(Comparison.Products.Catalog, identity, route,
                route.Selections[selectionIndex], compareComposition: true);

            Comparison.CapturedOutput.WriteLine(routeId + " | " + selectionIndex + " | " + result.Detail);
            Assert.Equal("PASS", result.Status);
        }
    }

    private IcRuleRouteComparisonResult AppendDynamicProductComparison(IcRuleRouteComparisonResult baseline,
        CompiledComposition expected, CapabilityRouteIdentity identity, IcRuleSelection selection, IcRuleCompileRequest request,
        IReadOnlyList<FirmwareArtifactPayload>? capturedArtifacts = null, LegacyCombinerPostbuildCommandPlan? postbuildPlan = null)
    {
        IcCatalogSelectionDeclaration declaration = DynamicDeclaration(identity, selection);
        BuiltInFirmwareSourceResult<CompiledComposition> candidate = products.DynamicSource.Compilation.CompileDynamicRequest(identity,
            declaration, request, (expected.V2Details.Provenance.Context as IPhysicalCompilationContext)?.TopologySelection,
            capturedArtifacts: capturedArtifacts);
        if (candidate is BuiltInFirmwareSourceResult<CompiledComposition>.Available available && postbuildPlan is not null)
        {
            try
            {
                _ = RuntimeReferenceCompilationProof.CreateLegacyPostbuild(available.Value, postbuildPlan);
            }
            catch (ArgumentException error)
            {
                return baseline with { Status = "DIFF", Detail = baseline.Detail + "; Composition.RuntimeReferenceProof=" + error.Message };
            }
        }
        return AppendDynamicResult(baseline, expected, candidate);
    }

    private IcRuleRouteComparisonResult AppendDynamicBankProductComparison(IcRuleRouteComparisonResult baseline,
        CompiledComposition expected, CapabilityRouteIdentity identity, IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        BuiltInFirmwareSourceResult<CompiledComposition> candidate = products.DynamicSource.Compilation.CompileBankReplace(identity,
            DynamicDeclaration(identity, selection), request);
        if (candidate is BuiltInFirmwareSourceResult<CompiledComposition>.Available available)
        {
            Dictionary<string, LegacyCombinerPostbuildCommandPlan> plans = BankPostbuildPlans(identity, request);
            Exception? expectedRefusal = Record.Exception(() =>
            {
                _ = RuntimeReferenceCompilationProof.CreateBankReplace(expected, plans);
            });
            Exception? actualRefusal = Record.Exception(() =>
            {
                _ = RuntimeReferenceCompilationProof.CreateBankReplace(available.Value, plans);
            });
            return AppendBankProofResult(baseline, expected, available.Value, expectedRefusal, actualRefusal, identity.RouteId);
        }
        return AppendDynamicResult(baseline, expected, candidate);
    }

    private IcCatalogSelectionDeclaration DynamicDeclaration(CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        return row.Publication.Selections.First(declaration => IcRuleRouteComparisonFixture.MatchesSelection(
            declaration, selection.Binding.Id, selection.Layout.Id, selection.Plan.Id, selection.Facts));
    }

    private static IcRuleRouteComparisonResult AppendDynamicResult(IcRuleRouteComparisonResult baseline,
        CompiledComposition expected, BuiltInFirmwareSourceResult<CompiledComposition> candidate, string key = "")
    {
        if (candidate is BuiltInFirmwareSourceResult<CompiledComposition>.Refused refused)
        {
            return baseline with { Status = "DIFF", Detail = baseline.Detail + "; Composition.Refusal=" + refused.Refusal.Fact };
        }
        CompiledComposition actual = candidate.Require();
        List<PlanDifference> differences = CompositionDifferences(expected, actual);
        return MatchesExpectedDifferences(key, [.. differences]) ? baseline : baseline with
        {
            Status = "DIFF",
            Detail = baseline.Detail + "; " + string.Join("; ", differences.Select(static difference =>
                "Composition." + difference.Path + ": expected=" + difference.Expected + ", actual=" + difference.Actual)),
        };
    }

    private static void AddPhysicalCompositionDifferences(CompiledComposition expected, CompiledComposition actual,
        List<PlanDifference> differences)
    {
        if (expected.V2Details.Provenance.Context is not IPhysicalCompilationContext left ||
            actual.V2Details.Provenance.Context is not IcPhysicalMapCompilationContext right)
        {
            return;
        }
        (string Field, object? Expected, object? Actual)[] fields =
        [
            ("Physical.MapId", left.MapId, right.MapId), ("Physical.Geometry", left.Geometry, right.Geometry),
            ("Physical.DisplayName", left.DisplayName, right.DisplayName),
            ("Physical.CapacityBytes", left.CapacityBytes, right.CapacityBytes),
            ("Physical.TopologyRequirement", left.TopologyRequirement, right.TopologyRequirement),
            ("Physical.TopologySelection", left.TopologySelection, right.TopologySelection),
            ("Physical.SourceEnvelope", left.SourceEnvelope, right.SourceEnvelope),
            ("Physical.BankInstances", left.BankInstances, right.BankInstances),
            // Bank-scoped validations reach a bank-local composition only when it has one, so compare the banks themselves.
            ("Physical.BankReference.Banks", left.BankReference?.Banks, right.BankReference?.Banks),
            ("Physical.BankReference.LayoutComposition", left.BankReference?.LayoutComposition, right.BankReference?.LayoutComposition),
            ("Physical.BankReference.Reference", left.BankReference?.Reference, right.BankReference?.Reference),
            ("Physical.BankReference.DefinitionContentHash", left.BankReference?.DefinitionContentHash,
                right.BankReference?.DefinitionContentHash),
            ("Physical.BankReference.BankCapacityBytes", left.BankReference?.BankCapacityBytes, right.BankReference?.BankCapacityBytes),
            ("Physical.BankReference.LocalBankRange", left.BankReference?.LocalBankRange, right.BankReference?.LocalBankRange),
            ("Physical.BankReference.FinalizationKind", left.BankReference?.FinalizationKind, right.BankReference?.FinalizationKind),
            ("Physical.AllowsConditionalProcessor", left.AllowsConditionalProcessor, right.AllowsConditionalProcessor),
            ("Physical.ProcessorWriteViewIds", left.ProcessorWriteViewIds, right.ProcessorWriteViewIds),
            ("Physical.NvtEndFlagResolution", left.NvtEndFlagResolution, right.NvtEndFlagResolution),
            ("Physical.ResolvedMetadataStructures", left.ResolvedMetadataStructures, right.ResolvedMetadataStructures),
            // A nested comparison may hold an IC composition on both sides, which keeps its captures on its own context.
            ("Physical.CapturedArtifacts", (expected.V2Details.Provenance.Context as MapBoundV2CompilationContext)?.ResolvedMap.ArtifactIdentities ??
                (IEnumerable<FirmwareArtifactIdentity>?)(expected.V2Details.Provenance.Context as IcPhysicalMapCompilationContext)?.CapturedArtifacts,
                right.CapturedArtifacts),
        ];
        foreach ((string field, object? expectedValue, object? actualValue) in fields)
        {
            if (field == "Physical.BankReference.DefinitionContentHash" &&
                DynamicIdentityDifferences.Contains(field, StringComparer.Ordinal) &&
                right.BankReference is IcReferenceBankCompilationContext bank)
            {
                string definitionHash = CompiledComposition.CalculateIcBankDefinitionFingerprint(
                    actual.V2Details.Provenance.IcIdentity!,
                    bank.LayoutComposition, bank.Banks[0].LocalComposition, bank.LocalBankRange, bank.FinalizationKind);
                if (StringComparer.Ordinal.Equals(bank.DefinitionContentHash, definitionHash) &&
                    StringComparer.Ordinal.Equals(bank.DefinitionContentHash, actual.V2Details.Provenance.DefinitionContentHash))
                {
                    continue;
                }
                differences.Add(new PlanDifference(field, definitionHash,
                    bank.DefinitionContentHash == definitionHash
                        ? actual.V2Details.Provenance.DefinitionContentHash : bank.DefinitionContentHash));
                continue;
            }
            differences.AddRange(field == "Physical.NvtEndFlagResolution"
                ? IcMetadataComparisonFixture.CompareEndFlagReadRevision(left.MapId, left.NvtEndFlagResolution,
                    right.NvtEndFlagResolution, field)
                : IcContractStructuralComparer.AllDifferences(expectedValue, actualValue, field));
        }
    }
}
