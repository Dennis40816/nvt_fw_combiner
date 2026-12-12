// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private void AppendMappings()
        {
            // Initialize already admitted mappings through V2. Keep the IC processor declaration check at its original stage.
            if (selection.Plan.UsesRuntimeMappings && selection.ActiveIntegritySteps.FirstOrDefault() is { } processor)
            {
                _ = CompositionOperationDefinition.RunProcessor(processor.Id ?? processor.Run!,
                    processor.Sequence ?? int.MaxValue, processor.Overlap ?? OverlapPolicy.Reject,
                    processor.Reason ?? selection.Plan.Id, processor.Run!);
            }

            if (request.Mappings.Select(static mapping => mapping.Sequence).Distinct().Count() != request.Mappings.Length)
            {
                throw selection.Error(IcFileErrorCode.DuplicateId, "user-mappings.sequence");
            }
            foreach (ExplicitMapping mapping in request.Mappings.OrderBy(static mapping => mapping.Sequence).ThenBy(static mapping => mapping.MappingId, StringComparer.Ordinal))
            {
                IcResolvedInput input = request.Inputs.FirstOrDefault(input => input.BindingId == mapping.SourceBindingId)
                    ?? throw selection.Error(IcFileErrorCode.DanglingReference, mapping.SourceBindingId);
                IcMappingPolicy[] policies = [.. selection.Plan.UserMappings.Where(policy => policy.Input == input.SlotId)];
                if (policies is not [IcMappingPolicy policy])
                {
                    throw selection.Error(IcFileErrorCode.InvalidField, input.SlotId);
                }
                if (mapping.TargetSpaceId != CompositionAddressSpaceIds.OutputImage || mapping.TargetRegionId is not null ||
                    mapping.OverlapPolicy != policy.Overlap || policy.LengthPolicy != "exact" || policy.OnProtected != "enforce" ||
                    (selection.Plan.Traits.IsCtrlRam && mapping.OperationKind != ExplicitMappingOperationKind.ReplaceRange))
                {
                    throw selection.Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }

                IcRegion target = MappingTarget(policy, AdmitMappingPolicyRoot(policy), mapping);
                if (target.Access is not ("explicit" or "whole") ||
                    (!selection.Plan.Traits.IsCtrlRam && mapping.Alignment != (target.Alignment ?? 1)) ||
                    (target.Access == "whole" && target.Range != mapping.TargetRange) ||
                    (selection.Plan.Traits.IsCtrlRam && (target.Kind != "ctrlram" || target.Owner != "tp")))
                {
                    throw selection.Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }

                CompositionOperationKind kind = mapping.OperationKind switch
                {
                    ExplicitMappingOperationKind.CopyRange => CompositionOperationKind.CopyRange,
                    ExplicitMappingOperationKind.ReplaceRange => CompositionOperationKind.ReplaceRange,
                    _ => throw selection.Error(IcFileErrorCode.UnsupportedStepKind, mapping.MappingId),
                };
                Operations.Add(Value(StepLowering.Lower(new ResolvedStep(mapping.MappingId,
                    mapping.Sequence, kind,
                    mapping.TargetSpaceId, mapping.TargetRange, mapping.OverlapPolicy, mapping.Reason, selection.Plan.Mark)
                {
                    SourceSpaceId = input.BindingId,
                    SourceRange = mapping.SourceRange,
                    Provenance = mapping.Provenance,
                })));
            }
            ValidateMappingProcessorOrder();
        }

        private void ValidateGeneralReplaceTargets(IcMappingPolicy policy)
        {
            IcAddressedRange root = AdmitMappingPolicyRoot(policy);
            foreach (ExplicitMapping mapping in request.Mappings)
            {
                _ = MappingTarget(policy, root, mapping);
            }
        }

        private IcAddressedRange AdmitMappingPolicyRoot(IcMappingPolicy policy)
        {
            IcAddressedRange root = GeneralMappingRoot(policy);
            if (policy.AllowedRegions.IsEmpty)
            {
                throw selection.Error(IcFileErrorCode.InvalidField, "general-mapping-policy");
            }
            foreach (string id in policy.AllowedRegions)
            {
                if (!selection.Layout.Regions.ContainsKey(id))
                {
                    throw selection.Error(IcFileErrorCode.MissingFact, id);
                }
            }
            return selection.Layout.Regions.Values.Any(region => region.Origin == "map" && region.Space != root.Space)
                ? throw selection.Error(IcFileErrorCode.UnsupportedPlan, "general-address-space")
                : root;
        }

        private IcRegion MappingTarget(IcMappingPolicy policy, IcAddressedRange root, ExplicitMapping mapping)
        {
            return policy.AllowedRegions.Select(id => selection.Layout.Regions[id])
                .Where(region => region.Origin == "map" && region.Space == root.Space &&
                    root.Range.Contains(region.Range) && region.Range.Contains(mapping.TargetRange))
                .MinBy(static region => region.Range.Length)
                ?? throw selection.Error(IcFileErrorCode.InvalidField, mapping.MappingId);
        }

        private IcAddressedRange GeneralMappingRoot(IcMappingPolicy policy)
        {
            if (policy.Root != CompositionAddressSpaceIds.OutputImage)
            {
                return selection.Layout.Regions.TryGetValue(policy.Root, out IcRegion? region) && region.Origin == "map"
                    ? new IcAddressedRange(region.Space, region.Range)
                    : throw selection.Error(IcFileErrorCode.MissingFact, "general-mapping-policy.root");
            }

            string[] spaces = [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")
                .Select(static region => region.Space).Distinct(StringComparer.Ordinal)];
            return spaces is [string space]
                ? new IcAddressedRange(space, new ByteRange(0, Spaces[CompositionAddressSpaceIds.OutputImage].Length))
                : throw selection.Error(IcFileErrorCode.UnsupportedPlan, "general-address-space");
        }

        private void AdmitRuntimeReferenceInputs()
        {
            IReadOnlyList<CompositionIssue> issues = IcContractProjector.ValidateRuntimeReferenceRequest(selection, new(
                request.Inputs.Select(static input => input is null ? null! : input.ToMappingBinding()),
                request.Mappings));
            if (issues.Count != 0)
            {
                throw CompilationError(selection, issues);
            }
        }

        private int NextOperationSequence()
        {
            return checked(Operations.Select(static operation => operation.Sequence).DefaultIfEmpty(-1).Max() + 1);
        }

        private int? DeclaredProcessorSequence(IcStep step)
        {
            return request.FirmwareVersionEdit is null ? step.Sequence : step.Sequence ?? int.MaxValue;
        }

        private void ValidateMappingProcessorOrder()
        {
            foreach (IcStep step in selection.ActiveIntegritySteps)
            {
                if (DeclaredProcessorSequence(step) is { } processorSequence)
                {
                    List<CompositionIssue> issues = [];
                    V2RuntimeReferenceAdmission.ValidateProcessorOrder(request.Mappings, processorSequence,
                        step.Id ?? step.Run ?? selection.Plan.Id, issues);
                    if (issues.Count != 0)
                    {
                        throw CompilationError(selection, issues);
                    }
                }
            }
        }

        private void CheckOverlaps(List<CompositionIssue> issues)
        {
            if (selection.LaterWriteWins)
            {
                return;
            }

            V2CompositionPlanCompiler.ValidateOperationOverlaps(selection.Plan.UserMappings.IsEmpty ? Operations
                : [.. Operations.Where(static operation => operation.Kind != CompositionOperationKind.RunExternalProcessor)], issues);
        }

        private CompositionPlan LowerGeneral()
        {
            if (request.FirmwareVersionEdit is not null)
            {
                throw selection.Error(IcFileErrorCode.InvalidCompilation, InvalidVersionEdit);
            }
            if (!selection.Layout.Banks.IsEmpty)
            {
                throw selection.Error(IcFileErrorCode.UnsupportedPlan, "bank-processing");
            }
            if (!selection.Layout.RegionIssues.IsEmpty)
            {
                throw new IcBindingException(selection.Layout.RegionIssues[0]);
            }

            bool merge = selection.Plan.Traits.IsLogical;
            if (!request.Processors.IsEmpty || selection.Plan.AllSteps.Any() ||
                selection.Plan.UserMappings.Length != 1 ||
                selection.Plan.Initial.Kind != (merge ? IcInitialKind.Blank : IcInitialKind.Clone))
            {
                throw selection.Error(IcFileErrorCode.UnsupportedPlan, selection.Plan.Id);
            }

            IcMappingPolicy policy = selection.Plan.UserMappings[0];
            if (!selection.Layout.Inputs.TryGetValue(policy.Input, out IcInput? source) || source.Kind != "source" ||
                !source.Sizes.IsEmpty || source.Padding is not null || source.TooShort != "reject" ||
                source.TooLong is not ("coverage-warning" or "reject"))
            {
                throw selection.Error(IcFileErrorCode.UnsupportedPlan, "general-source-normalization");
            }
            if (policy.Overlap != OverlapPolicy.Reject || policy.LengthPolicy != "exact" || policy.OnProtected != "warn" ||
                (merge && (policy.Root != CompositionAddressSpaceIds.OutputImage || !policy.AllowedRegions.IsEmpty)))
            {
                throw selection.Error(IcFileErrorCode.UnsupportedPlan, "general-mapping-policy");
            }

            // Reuse IC input declarations, counts, initializer extent and binding
            // admission. General stages retain actual concrete source lengths.
            Initialize();
            long capacity = Spaces[CompositionAddressSpaceIds.OutputImage].Length;
            V2ExplicitMappingInputBinding[] bindings = [.. request.Inputs.Select(static input => input.ToMappingBinding())];
            List<CompositionIssue> issues = [];
            CompositionPlan? plan;
            if (merge)
            {
                V2LogicalOutputCompileRequest logical = new(new GeneralMergeOutputInitializer(capacity,
                    selection.Plan.Initial.Fill!.Value), bindings, request.Mappings);
                plan = GeneralRuleLowering.LowerRuleLogicalOutput(policy.Input, logical, issues);
            }
            else
            {
                ValidateGeneralReplaceTargets(policy);
                FirmwareRegion[] regions = [.. selection.Layout.Regions.Values
                    .Where(static region => region.Origin == "map").Select(region => IcContractProjector.ProjectRegion(region, selection.Plan.Mark))];
                CompiledRegionAccessContract access = GeneralAccess(policy, regions);
                plan = GeneralRuleLowering.LowerRuleReferenceReplace(selection.Plan.Initial.Input!, policy.Input,
                    capacity, regions, access, new V2RuntimeReferenceReplaceCompileRequest(bindings, request.Mappings), issues);
            }

            return plan ?? throw CompilationError(selection, issues);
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
                    throw selection.Error(IcFileErrorCode.DanglingReference, id);
                }
                RegionAccessKind access = selection.Layout.Regions[id].Access switch
                {
                    "explicit" => RegionAccessKind.ExplicitRange,
                    "whole" => RegionAccessKind.Whole,
                    "hidden" => RegionAccessKind.Hidden,
                    "read-only" => RegionAccessKind.ReadOnly,
                    _ => throw selection.Error(IcFileErrorCode.UnsupportedPlan, id),
                };
                requirements.Add(new CompiledRegionAccessRequirement(id, access, selection.Plan.Id, [], chain));
            }
            return new CompiledRegionAccessContract(requirements, []);
        }
    }
}
