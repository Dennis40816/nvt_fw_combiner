// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares General requests and explicit grouped or fixed-input route selections.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static CompiledComposition CompileSelectedStandard(CapabilityRouteIdentity identity, IcRuleSelection rule)
    {
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.StandardMergeByIc[identity.IcId];
        if (registration.SelectionGroupMapVariantSetId is null)
        {
            return CanonicalCompiledRouteInventory.Resolve(identity).Composition;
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
        registration.TryCompile(map.CapacityBytes, null, slots, artifacts,
            out CompiledComposition? composition, out IReadOnlyList<CompositionIssue> issues);
        return composition is not null && issues.Count == 0 && composition.V2Details.Provenance.ResolvedMap.ImageMap.MapId == map.MapId
            ? composition : throw new InvalidDataException(string.Join(", ", issues.Select(static issue => issue.Code)));
    }

    private static IcRuleRouteComparisonResult CompareGeneral(
        IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleSelection rule)
    {
        CompiledComposition? existing;
        IcRuleCompileRequest request;
        if (rule.Plan.Kind == ExperienceIds.GeneralMerge)
        {
            long capacity = checked((long)((IcFileResult<ulong>.Success)HexRangeParser.ParseUnsigned(
                rule.Facts["setting.requested-output-length"].Text, rule.Plan.Mark)).Value);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
            GeneralMergeV2CandidateRegistration registration = BuiltInV2RegistrationRegistry.GeneralMergeByIc[route.IcId];
            V2CompositionPlanCompileResult result = registration.Bundle.CompileLogicalOutput(registration.ProfileId,
                registration.ProfileVersion, route.IcId,
                new V2LogicalOutputCompileRequest(new GeneralMergeOutputInitializer(capacity),
                    [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping]));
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
            existing = registration.Compile(map.CapacityBytes,
                [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)], [mapping]).CompiledComposition;
            request = new IcRuleCompileRequest(
                [new IcResolvedInput(GeneralReplaceV2Registration.ReferenceAddressSpaceId, "reference-base", map.CapacityBytes),
                 new IcResolvedInput("source-1", "source", 2)], [mapping], []);
        }
        return existing is null
            ? new IcRuleRouteComparisonResult("BLOCKED", false, "existing General compiler rejected the shared typed mapping")
            : CompareCompiled(existing, IcRuleCompiler.Compile(catalog, rule, request),
                expandedIcId: rule.Plan.Kind == ExperienceIds.GeneralMerge ? route.IcId : null);
    }

    private static ExplicitMapping GeneralMapping(ExplicitMappingOperationKind kind, ByteRange target)
    {
        return new ExplicitMapping("route-comparison-general", 1, kind, "source-1", new ByteRange(0, 2),
            CompositionAddressSpaceIds.OutputImage, target, OverlapPolicy.Reject, 1, "Synthetic General comparison mapping");
    }

    private static IcRuleRouteComparisonResult CompareCompiled(
        CompiledComposition existing, IcFileResult<IcCompiledRulePlan> result, CompositionPlan? comparisonPlan = null,
        string? expandedIcId = null)
    {
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return Block("IC-rule compile", failure.Error);
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        ImmutableArray<PlanDifference> differences = [.. NeutralPlanComparison.Compare(comparisonPlan ?? existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareNaming(existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride,
                expandedIcId is null ? compiled.Naming.Template : ExpandIc(expandedIcId, compiled.Naming), !compiled.Naming.Locked)];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "operation/address-space contracts and naming template/override equal" :
                string.Join("; ", differences.Select(static difference =>
                    $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")));
    }

    // The V2 General Merge profiles store one already expanded name per IC.
    private static string ExpandIc(string icId, IcNaming naming)
    {
        IcNamingToken token = Assert.Single(naming.Tokens);
        Assert.Equal("compiled-ic", token.Fact);
        Assert.Equal("lowercase", token.Formatter);
        return naming.Template.Replace("{" + token.Id + "}", icId.ToLowerInvariant(), StringComparison.Ordinal);
    }

    private static IcRuleRouteComparisonResult CompareFixedCtrlRam(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleInventoryRoute inventory,
        IcRuleSelection rule, IcExternalInvocation declaration, string run)
    {
        // This exact fixed-source declaration is distinct from the runtime
        // mapping registration sharing its route. Do not invent a mapping.
        const string profileId = "nt51926-ctrlram-replace-fw141-cascade";
        const string profileVersion = "0.7.0";
        if (inventory.IcId != "NT51926" || !rule.Binding.Id.StartsWith(profileId + "@", StringComparison.Ordinal))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "no exact fixed-source comparison profile");
        }
        CtrlRamV2Route route = CtrlRamV2RouteRegistry.All.First(item => item.Key.IcId == inventory.IcId &&
            item.Key.Branch == LegacyCombinerPostbuildBranch.Cascade);
        BuiltInV2Bundle bundle = BuiltInV2BundleRegistry.All[route.BundleId];
        FirmwareFamilyResolutionDefinition family = bundle.GetFirmwareFamily(profileId, profileVersion);
        FirmwareImageMap map = family.ImageMaps.First(item => item.MapId == identity.MapVariant);
        if (!TryBuildReference(family, map, checked((int)map.CapacityBytes), rule.Facts, out byte[] reference, out string blocker))
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, blocker);
        }

        V2CompositionPlanCompileResult old = bundle.Compile(profileId, profileVersion, inventory.IcId,
            ExperienceIds.CtrlRamReplace, map.CapacityBytes,
            [new FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, reference)]);
        if (old.CompiledComposition is not { } existing)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false,
                "existing fixed CtrlRAM compiler: " + string.Join(", ", old.Issues.Select(static issue => issue.Code)));
        }
        if (existing.V2Details.Provenance.ResolvedMap.ImageMap.MapId != identity.MapVariant)
        {
            return new IcRuleRouteComparisonResult("BLOCKED", false, "fixed-source compiler selected another canonical map");
        }
        CompositionOperation processor = existing.Plan.OrderedOperations.First(static operation =>
            operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ExternalProcessorInvocation invocation = processor.ExternalProcessorInvocation!;
        LegacyCombinerPostbuildProfile postbuild = BuiltInPostbuildProfileCatalog.GetProfiles(inventory.IcId)
            .First(static item => item.ProcessorId == "nfc.nt51926.ctrlram-postbuild-fw1.4.1");
        LegacyCombinerPostbuildCommandPlan command = postbuild.ResolvePlan(
            postbuild.PlanSelectors.Single(static selector =>
                selector.Kind == LegacyCombinerPostbuildPlanSelectorKind.GenericCascade), 2);
        ImmutableArray<PlanDifference> tools = CompareToolCommandFacts(rule.Layout, declaration, command.Commands, postbuild.ProcessorId);
        IcResolvedProcessor resolution = new(invocation.ProcessorId, invocation.ToolBindingId, command.ProtocolPlan, processor.OverlapPolicy);
        IcRuleCompileRequest request = new([.. existing.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run, resolution));
        ExternalProcessorInvocation bound = new(invocation.ProcessorId, invocation.ToolBindingId,
            invocation.AllowedReadRanges, invocation.AllowedWriteRanges, invocation.StagedSourceBindings,
            invocation.AllowedWriteRangeSections, invocation.StagedArtifactBindings, invocation.OutputAssertions, command.ProtocolPlan);
        CompositionPlan comparisonPlan = new(existing.Plan.Initializations, existing.Plan.OutputSpaceId,
            existing.Plan.AddressSpaces, existing.Plan.OrderedOperations.Select(operation => operation == processor
                ? CompositionOperation.RunExternalProcessor(operation.OperationId, operation.Sequence, operation.TargetSpaceId,
                    operation.TargetRange, bound, operation.OverlapPolicy, operation.Reason, operation.Provenance)
                : operation));
        IcRuleRouteComparisonResult comparison = CompareCompiled(existing, IcRuleCompiler.Compile(catalog, rule, request), comparisonPlan);
        return comparison with
        {
            Status = !tools.IsEmpty && comparison.Compared ? "DIFF" : comparison.Status,
            Detail = "fixed-source staging contract: " + comparison.Detail + (tools.IsEmpty ? string.Empty :
                "; " + string.Join("; ", tools.Select(static difference =>
                    $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}"))),
        };
    }
}
