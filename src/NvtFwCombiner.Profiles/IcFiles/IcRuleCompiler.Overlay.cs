// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private void AppendOverlay(IcStep step)
        {
            if (!step.FromFields.IsEmpty || step.To is not { Space: CompositionAddressSpaceIds.OutputImage } target)
            {
                throw Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString());
            }

            IcAddressedRange destination = Range(target);
            List<ExclusiveMergeSlot> slots = [];
            for (int index = 0; index < step.OverlaySources.Length; index++)
            {
                IcEndpoint endpoint = step.OverlaySources[index];
                IcAddressedRange source;
                if (selection.Layout.Inputs.TryGetValue(endpoint.Space, out IcInput? declaration))
                {
                    if (!selection.Plan.UsesInputs.Contains(endpoint.Space, StringComparer.Ordinal))
                    {
                        throw Error(IcFileErrorCode.DanglingReference, endpoint.Space);
                    }
                    bool selected = selection.Facts.ContainsKey(endpoint.Space);
                    bool captured = request.Inputs.Any(input => input.SlotId == endpoint.Space);
                    if (!declaration.Required && selected && !captured)
                    {
                        throw Error(IcFileErrorCode.InvalidField, endpoint.Space);
                    }
                    if (!declaration.Required && !selected)
                    {
                        continue;
                    }
                    IcResolvedInput input = Input(endpoint.Space);
                    source = endpoint is IcEndpoint.WholeInput
                        ? new IcAddressedRange(input.BindingId, new ByteRange(0, input.Length)) : Range(endpoint);
                }
                else
                {
                    source = endpoint is not IcEndpoint.WholeInput &&
                        Spaces.TryGetValue(endpoint.Space, out AddressSpace? work) && work.Mutability == AddressSpaceMutability.Mutable &&
                        endpoint.Space != destination.Space
                        ? Range(endpoint) : throw Error(IcFileErrorCode.DanglingReference, endpoint.Space);
                }

                IcEndpoint? declaredPlacement = step.OverlayPlacements.IsEmpty ? null : step.OverlayPlacements[index];
                IcAddressedRange placement = declaredPlacement is not null ? Range(declaredPlacement)
                    : new IcAddressedRange(destination.Space, source.Range);
                if (placement.Space != destination.Space || !Spaces[source.Space].Contains(source.Range) ||
                    !destination.Range.Contains(placement.Range) || placement.Range.Length != source.Range.Length)
                {
                    throw Error(IcFileErrorCode.RegionOutsideParent, endpoint.Space);
                }

                string slotId = step.OverlaySources.Count(candidate => candidate.Space == endpoint.Space) > 1
                    ? endpoint.Space + "-" + index.ToString(CultureInfo.InvariantCulture) : endpoint.Space;
                slots.Add(new ExclusiveMergeSlot(slotId, source.Space, source.Range, placement.Range));
            }

            string id = step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}";
            Operations.Add(CompositionOperation.ExclusiveMerge(id, step.Sequence ?? NextOperationSequence(),
                destination.Space, slots, step.Overlap!.Value, step.Reason ?? selection.Plan.Id));
        }
    }
}
