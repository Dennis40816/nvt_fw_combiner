// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private static IcFileResult<IcCompiledRulePlan> CompileGeneral(
        IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
    {
        if (!selection.Layout.Banks.IsEmpty)
        {
            return Failure(selection, IcFileErrorCode.UnsupportedPlan, "bank-processing");
        }
        if (!selection.Layout.RegionIssues.IsEmpty)
        {
            return new IcFileResult<IcCompiledRulePlan>.Failure(selection.Layout.RegionIssues[0]);
        }

        Compilation state = new(catalog, selection, request);
        CompositionPlan plan = state.LowerGeneral();
        return new IcFileResult<IcCompiledRulePlan>.Success(new IcCompiledRulePlan(plan, selection.Naming));
    }

    private sealed partial class Compilation
    {
        internal CompositionPlan LowerGeneral()
        {
            bool merge = selection.Plan.Kind == ExperienceIds.GeneralMerge;
            if (!request.Processors.IsEmpty || !selection.Plan.Pre.IsEmpty || !selection.Plan.Steps.IsEmpty || !selection.Plan.Post.IsEmpty ||
                selection.Plan.UserMappings.Length != 1 ||
                selection.Plan.Initial.Kind != (merge ? IcInitialKind.Blank : IcInitialKind.Clone))
            {
                throw Error(IcFileErrorCode.UnsupportedPlan, selection.Plan.Id);
            }

            IcMappingPolicy policy = selection.Plan.UserMappings[0];
            if (!selection.Layout.Inputs.TryGetValue(policy.Input, out IcInput? source) || source.Kind != "source" ||
                !source.Sizes.IsEmpty || source.Padding is not null || source.TooShort != "reject" ||
                source.TooLong is not ("coverage-warning" or "reject"))
            {
                throw Error(IcFileErrorCode.UnsupportedPlan, "general-source-normalization");
            }
            if (policy.Overlap != OverlapPolicy.Reject || policy.LengthPolicy != "exact" || policy.OnProtected != "warn" ||
                (merge && (policy.Root != CompositionAddressSpaceIds.OutputImage || !policy.AllowedRegions.IsEmpty)))
            {
                throw Error(IcFileErrorCode.UnsupportedPlan, "general-mapping-policy");
            }

            // Reuse IC input declarations, counts, initializer extent and binding
            // admission. General stages retain actual concrete source lengths.
            Initialize();
            long capacity = Spaces[CompositionAddressSpaceIds.OutputImage].Length;
            V2ExplicitMappingInputBinding[] bindings = [.. request.Inputs.Select(static input =>
                new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length))];
            List<CompositionIssue> issues = [];
            CompositionPlan? plan;
            if (merge)
            {
                V2LogicalOutputCompileRequest logical = new(new GeneralMergeOutputInitializer(capacity,
                    selection.Plan.Initial.Fill!.Value), bindings, request.Mappings);
                plan = V2GeneralRuleLowering.LowerRuleLogicalOutput(policy.Input, logical, issues);
            }
            else
            {
                ValidateGeneralReplaceTargets(policy);
                FirmwareRegion[] regions = [.. selection.Layout.Regions.Values
                    .Where(static region => region.Origin == "map").Select(ProjectGeneralRegion)];
                CompiledRegionAccessContract access = GeneralAccess(policy, regions);
                plan = V2GeneralRuleLowering.LowerRuleReferenceReplace(selection.Plan.Initial.Input!, policy.Input,
                    capacity, regions, access, new V2RuntimeReferenceReplaceCompileRequest(bindings, request.Mappings), issues);
            }

            return plan ?? throw Error(IcFileErrorCode.InvalidCompilation, issues[0].Code);
        }

        private void ValidateGeneralReplaceTargets(IcMappingPolicy policy)
        {
            IcAddressedRange root = GeneralMappingRoot(policy);
            if (policy.AllowedRegions.IsEmpty)
            {
                throw Error(IcFileErrorCode.InvalidField, "general-mapping-policy");
            }
            foreach (string id in policy.AllowedRegions)
            {
                if (!selection.Layout.Regions.ContainsKey(id))
                {
                    throw Error(IcFileErrorCode.MissingFact, id);
                }
            }
            if (selection.Layout.Regions.Values.Any(region => region.Origin == "map" && region.Space != root.Space))
            {
                throw Error(IcFileErrorCode.UnsupportedPlan, "general-address-space");
            }
            foreach (ExplicitMapping mapping in request.Mappings)
            {
                if (!root.Range.Contains(mapping.TargetRange) || !policy.AllowedRegions.Any(id =>
                    selection.Layout.Regions.TryGetValue(id, out IcRegion? region) && region.Origin == "map" &&
                    region.Space == root.Space && root.Range.Contains(region.Range) && region.Range.Contains(mapping.TargetRange)))
                {
                    throw Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }
            }
        }

        private IcAddressedRange GeneralMappingRoot(IcMappingPolicy policy)
        {
            if (policy.Root != CompositionAddressSpaceIds.OutputImage)
            {
                return selection.Layout.Regions.TryGetValue(policy.Root, out IcRegion? region) && region.Origin == "map"
                    ? new IcAddressedRange(region.Space, region.Range)
                    : throw Error(IcFileErrorCode.MissingFact, "general-mapping-policy.root");
            }

            string[] spaces = [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")
                .Select(static region => region.Space).Distinct(StringComparer.Ordinal)];
            return spaces is [string space]
                ? new IcAddressedRange(space, new ByteRange(0, Spaces[CompositionAddressSpaceIds.OutputImage].Length))
                : throw Error(IcFileErrorCode.UnsupportedPlan, "general-address-space");
        }

        private CompiledRegionAccessContract GeneralAccess(IcMappingPolicy policy, FirmwareRegion[] regions)
        {
            Dictionary<string, FirmwareRegion> index = regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
            List<CompiledRegionAccessRequirement> requirements = [];
            foreach (string id in policy.AllowedRegions)
            {
                if (!index.TryGetValue(id, out FirmwareRegion? region) ||
                    !CompiledRegionAccessContract.TryResolveGoverningRegionChain(region.Range, index, out FirmwareRegion[] chain))
                {
                    throw Error(IcFileErrorCode.DanglingReference, id);
                }
                RegionAccessKind access = selection.Layout.Regions[id].Access switch
                {
                    "explicit" => RegionAccessKind.ExplicitRange,
                    "whole" => RegionAccessKind.Whole,
                    "hidden" => RegionAccessKind.Hidden,
                    "read-only" => RegionAccessKind.ReadOnly,
                    _ => throw Error(IcFileErrorCode.UnsupportedPlan, id),
                };
                requirements.Add(new CompiledRegionAccessRequirement(id, access, selection.Plan.Id, [], chain));
            }
            return new CompiledRegionAccessContract(requirements, []);
        }

        private FirmwareRegion ProjectGeneralRegion(IcRegion region)
        {
            FirmwareRegionOwner owner = region.Owner switch
            {
                "system" => FirmwareRegionOwner.System,
                "dp" => FirmwareRegionOwner.Dp,
                "tp" => FirmwareRegionOwner.Tp,
                "ldc" => FirmwareRegionOwner.Ldc,
                "register" => FirmwareRegionOwner.Register,
                "customer" => FirmwareRegionOwner.Customer,
                "shared" => FirmwareRegionOwner.Shared,
                "reserved" => FirmwareRegionOwner.Reserved,
                "unknown" => FirmwareRegionOwner.Unknown,
                _ => throw Error(IcFileErrorCode.UnsupportedPlan, region.Id),
            };
            FirmwareRegionKind kind = region.Kind switch
            {
                "image" => FirmwareRegionKind.Image,
                "code" => FirmwareRegionKind.Code,
                "header" => FirmwareRegionKind.Header,
                "data" => FirmwareRegionKind.Data,
                "command" => FirmwareRegionKind.Command,
                "firmware-config" => FirmwareRegionKind.FirmwareConfig,
                "ctrlram" => FirmwareRegionKind.CtrlRam,
                "customer-information" => FirmwareRegionKind.CustomerInformation,
                "checksum" => FirmwareRegionKind.Checksum,
                "padding" => FirmwareRegionKind.Padding,
                "reserved" => FirmwareRegionKind.Reserved,
                "unmapped" => FirmwareRegionKind.Unmapped,
                _ => throw Error(IcFileErrorCode.UnsupportedPlan, region.Id),
            };
            FirmwareWriteConstraint constraint = region.Access switch
            {
                "explicit" => FirmwareWriteConstraint.ExplicitRange,
                "whole" => FirmwareWriteConstraint.WholeRegion,
                "hidden" or "read-only" => FirmwareWriteConstraint.Forbidden,
                _ => throw Error(IcFileErrorCode.UnsupportedPlan, region.Id),
            };
            return new FirmwareRegion(region.Id, region.Parent, owner, kind, region.Range, constraint,
                checked((int)(region.Alignment ?? 1)));
        }
    }
}
