// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        internal void AppendMappings()
        {
            // Initialize already admitted mappings through V2. Keep the IC processor declaration check at its original stage.
            if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && !selection.Plan.UserMappings.IsEmpty)
            {
                IcStep? processor = selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
                    .FirstOrDefault(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark));
                _ = processor is null ? null
                    : CompositionOperationDefinition.RunProcessor(processor.Id ?? processor.Run!,
                        DeclaredProcessorSequence(processor) ?? int.MaxValue,
                        processor.Overlap ?? OverlapPolicy.Reject, processor.Reason ?? selection.Plan.Id, processor.Run!);
            }

            if (request.Mappings.Select(static mapping => mapping.Sequence).Distinct().Count() != request.Mappings.Length)
            {
                throw Error(IcFileErrorCode.DuplicateId, "user-mappings.sequence");
            }
            foreach (ExplicitMapping mapping in request.Mappings.OrderBy(static mapping => mapping.Sequence).ThenBy(static mapping => mapping.MappingId, StringComparer.Ordinal))
            {
                IcResolvedInput input = request.Inputs.FirstOrDefault(input => input.BindingId == mapping.SourceBindingId)
                    ?? throw Error(IcFileErrorCode.DanglingReference, mapping.SourceBindingId);
                IcMappingPolicy[] policies = [.. selection.Plan.UserMappings.Where(policy => policy.Input == input.SlotId)];
                if (policies is not [IcMappingPolicy policy])
                {
                    throw Error(IcFileErrorCode.InvalidField, input.SlotId);
                }
                if (mapping.TargetSpaceId != CompositionAddressSpaceIds.OutputImage || mapping.TargetRegionId is not null ||
                    mapping.OverlapPolicy != policy.Overlap || policy.LengthPolicy != "exact" || policy.OnProtected != "enforce" ||
                    (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && mapping.OperationKind != ExplicitMappingOperationKind.ReplaceRange))
                {
                    throw Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }

                IcRegion[] targets = ValidateGeneralReplaceTarget(policy, AdmitMappingPolicyRoot(policy), mapping);
                IcRegion? target = targets.OrderBy(static region => region.Range.Length).FirstOrDefault();
                if (target is null || target.Access is not ("explicit" or "whole") ||
                    (selection.Plan.Kind != ExperienceIds.CtrlRamReplace && mapping.Alignment != (target.Alignment ?? 1)) ||
                    (target.Access == "whole" && target.Range != mapping.TargetRange) ||
                    (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && (target.Kind != "ctrlram" || target.Owner != "tp")))
                {
                    throw Error(IcFileErrorCode.InvalidField, mapping.MappingId);
                }

                CompositionOperationKind kind = mapping.OperationKind switch
                {
                    ExplicitMappingOperationKind.CopyRange => CompositionOperationKind.CopyRange,
                    ExplicitMappingOperationKind.ReplaceRange => CompositionOperationKind.ReplaceRange,
                    _ => throw Error(IcFileErrorCode.UnsupportedStepKind, mapping.MappingId),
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
                _ = ValidateGeneralReplaceTarget(policy, root, mapping);
            }
        }

        private IcAddressedRange AdmitMappingPolicyRoot(IcMappingPolicy policy)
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
            return selection.Layout.Regions.Values.Any(region => region.Origin == "map" && region.Space != root.Space)
                ? throw Error(IcFileErrorCode.UnsupportedPlan, "general-address-space")
                : root;
        }

        private IcRegion[] ValidateGeneralReplaceTarget(IcMappingPolicy policy, IcAddressedRange root, ExplicitMapping mapping)
        {
            IcRegion[] targets = [.. policy.AllowedRegions
                .Select(id => selection.Layout.Regions.TryGetValue(id, out IcRegion? region)
                    ? region : throw Error(IcFileErrorCode.MissingFact, id))
                .Where(region => region.Origin == "map" && region.Space == root.Space &&
                    root.Range.Contains(region.Range) && region.Range.Contains(mapping.TargetRange))];
            return root.Range.Contains(mapping.TargetRange) && targets.Length > 0
                ? targets : throw Error(IcFileErrorCode.InvalidField, mapping.MappingId);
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
    }
}
