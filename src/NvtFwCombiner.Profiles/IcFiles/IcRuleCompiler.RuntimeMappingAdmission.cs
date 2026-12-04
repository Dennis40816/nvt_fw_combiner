// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private void AdmitRuntimeMappings()
        {
            IcViewContract contract = selection.Contract
                ?? throw Error(IcFileErrorCode.MissingFact, "runtime-mapping-contract");
            string referenceSlot = selection.Plan.Initial.Input!;
            string sourceSlot = selection.Plan.UserMappings[0].Input;
            CompositionInputSlotDefinition Slot(string input)
            {
                string slot = contract.Bindings.First(binding => binding.SourceInput == input).Definition.SlotId;
                return contract.Inputs.First(definition => definition.SlotId == slot);
            }

            IcStep? processor = selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
                .FirstOrDefault(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark));
            CompositionOperationDefinition? processorDefinition = processor is null ? null
                : CompositionOperationDefinition.RunProcessor(processor.Id ?? processor.Run!,
                    DeclaredProcessorSequence(processor) ?? int.MaxValue,
                    processor.Overlap ?? OverlapPolicy.Reject, processor.Reason ?? selection.Plan.Id, processor.Run!);
            V2CompositionPlanCompiler.RuntimeReferenceReplaceProfileShape shape = new(
                Slot(referenceSlot), Slot(sourceSlot),
                new MutableCompositionProfileSpace(CompositionAddressSpaceIds.OutputImage,
                    CompositionProfileSpaceKind.OutputImage, new FixedProfileCapacity(selection.Layout.Size.Length!.Value),
                    new CloneProfileInitializer(referenceSlot)), processorDefinition);
            V2RuntimeReferenceReplaceCompileRequest replace = new(
                request.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)),
                request.Mappings);
            Dictionary<string, V2ExplicitMappingInputBinding> bindings = replace.Bindings.ToDictionary(
                static binding => binding.BindingId, StringComparer.Ordinal);
            CompiledRegionAccessContract access = Value(IcContractProjector.ProjectAccess(selection));
            FirmwareRegion[] regions = [.. Value(IcContractProjector.ProjectMemory(selection))!.Regions];
            V2CompositionPlanCompiler.LoweredRegionAccess lowered = new(access,
                new Dictionary<string, V2CompositionPlanCompiler.ResolvedRegionAccessRule>(StringComparer.Ordinal),
                regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal));
            List<CompositionIssue> issues = [];
            _ = V2CompositionPlanCompiler.ValidateRuntimeReferenceReplaceMappings(shape, selection.Layout.Size.Length.Value,
                regions, replace, bindings, lowered, issues);
            if (issues.Count != 0)
            {
                throw Error(issues);
            }
        }

        internal IcBindingException Refusal(List<CompositionIssue> issues)
        {
            return Error(issues);
        }

        internal List<CompositionIssue> OperationOverlapIssues()
        {
            List<CompositionIssue> issues = [];
            if (selection.LaterWriteWins)
            {
                return issues;
            }

            V2CompositionPlanCompiler.ValidateOperationOverlaps(selection.Plan.UserMappings.IsEmpty ? Operations
                : [.. Operations.Where(static operation => operation.Kind != CompositionOperationKind.RunExternalProcessor)], issues);
            return issues;
        }
    }
}
