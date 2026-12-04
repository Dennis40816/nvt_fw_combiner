// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares General requests and explicit grouped or fixed-input route selections.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private CompiledComposition CompileSelectedStandard(CapabilityRouteIdentity identity, IcRuleSelection rule)
    {
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.StandardMergeByIc[identity.IcId];
        if (registration.SelectionGroupMapVariantSetId is null)
        {
            return products.LoadCanonicalProduct(identity);
        }

        FirmwareImageMap map = registration.GetMapVariants(out _, out IReadOnlyList<CompositionIssue> mapIssues)
            .First(candidate => candidate.MapId == rule.Layout.Id);
        if (mapIssues.Count != 0)
        {
            throw new InvalidDataException(string.Join(", ", mapIssues.Select(static issue => issue.Code)));
        }
        FirmwareFamilyResolutionDefinition family = registration.GetFirmwareFamily();
        FirmwareArtifactPayload[] artifacts = [];
        if (family.CommonFirmwareVersionArtifactBindingId is { } versionBinding)
        {
            if (!TryBuildReference(family, map, checked((int)map.CapacityBytes), rule.Facts,
                out byte[] bytes, out string blocker, versionBinding))
            {
                throw new InvalidDataException(blocker);
            }
            artifacts = [new FirmwareArtifactPayload(versionBinding, bytes)];
        }

        string[] slots = [.. rule.Plan.UsesInputs.Where(slot => rule.Layout.Inputs[slot].Required || rule.Facts.ContainsKey(slot))];
        (CompiledComposition? composition, IReadOnlyList<CompositionIssue> issues) =
            CompileRegisteredProduct(registration, map.CapacityBytes, null, slots, artifacts);
        return composition is not null && issues.Count == 0 && composition.V2Details.Provenance.ResolvedMap.ImageMap.MapId == map.MapId
            ? composition : throw new InvalidDataException(string.Join(", ", issues.Select(static issue => issue.Code)));
    }

    private IcRuleRouteComparisonResult CompareGeneral(
        IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleSelection rule, bool compareComposition = false)
    {
        CompiledComposition? existing;
        IcRuleCompileRequest request;
        if (rule.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            long capacity = checked((long)((IcFileResult<ulong>.Success)HexRangeParser.ParseUnsigned(
                rule.Facts["setting.requested-output-length"].Text, rule.Plan.Mark)).Value);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
            V2CompositionPlanCompileResult result = CompileGeneralMergeProduct(route.IcId, capacity, mapping);
            existing = result.CompiledComposition;
            request = new IcRuleCompileRequest([new IcResolvedInput("source-1", "source", 2)], [mapping], []);
        }
        else
        {
            GeneralReplaceV2Registration registration = BuiltInV2RegistrationRegistry.GeneralReplaceByIc[route.IcId];
            FirmwareImageMap map = registration.GetMapVariants(out _, out _).First(candidate => candidate.MapId == rule.Layout.Id);
            FirmwareRegion dp = map.Regions.First(static region => region.Owner == FirmwareRegionOwner.Dp &&
                region.WriteConstraint == FirmwareWriteConstraint.ExplicitRange);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.ReplaceRange, new ByteRange(dp.Range.Start, 2));
            existing = CompileGeneralReplaceProduct(route.IcId, map.CapacityBytes,
                [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]).CompiledComposition;
            request = new IcRuleCompileRequest(
                [new IcResolvedInput(GeneralReplaceV2Registration.ReferenceAddressSpaceId, "reference-base", map.CapacityBytes),
                 new IcResolvedInput("source-1", "source", 2)], [mapping], []);
        }
        IcRuleRouteComparisonResult comparison = existing is null
            ? new IcRuleRouteComparisonResult("BLOCKED", false, "existing General compiler rejected the shared typed mapping")
            : CompareCompiled(existing, rule, IcRuleCompiler.Compile(catalog, rule, request),
                expandedIcId: rule.Plan.Kind == ExperienceIds.GeneralMerge ? route.IcId : null, inputs: request.Inputs);
        return compareComposition && existing is not null
            ? AppendDynamicProductComparison(comparison, existing, RouteIdentity(route.RouteId), rule, request)
            : comparison;
    }

    internal static ExplicitMapping GeneralMapping(ExplicitMappingOperationKind kind, ByteRange target)
    {
        return new ExplicitMapping("route-comparison-general", 1, kind, "source-1", new ByteRange(0, 2),
            CompositionAddressSpaceIds.OutputImage, target, OverlapPolicy.Reject, 1, "Synthetic General comparison mapping");
    }

    private static IcRuleRouteComparisonResult CompareCompiled(
        CompiledComposition existing, IcRuleSelection rule, IcFileResult<IcCompiledRulePlan> result,
        string? expandedIcId = null, ImmutableArray<IcResolvedInput> inputs = default)
    {
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return Block("IC-rule compile", failure.Error) with { V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan) };
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        ImmutableArray<PlanDifference> differences = [.. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, compiled.Validations),
            .. NeutralPlanComparison.CompareNaming(existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride,
                expandedIcId is null ? compiled.Naming.Template : ExpandIc(expandedIcId, compiled.Naming), !compiled.Naming.Locked)];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "operation/address-space contracts and naming template/override equal" :
                string.Join("; ", differences.Select(static difference =>
                    $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(existing.Plan),
            Projection = CompareContractProjection(existing, rule, compiled, inputs),
        };
    }

    // The V2 General Merge profiles store one already expanded name per IC.
    private static string ExpandIc(string icId, IcNaming naming)
    {
        IcNamingToken token = Assert.Single(naming.Tokens);
        Assert.Equal("compiled-ic", token.Fact);
        Assert.Equal("lowercase", token.Formatter);
        return naming.Template.Replace("{" + token.Id + "}", icId.ToLowerInvariant(), StringComparison.Ordinal);
    }

}
