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
            foreach (IcEndpoint endpoint in step.OverlaySources)
            {
                bool artifact = selection.Layout.Inputs.TryGetValue(endpoint.Space, out IcInput? declaration);
                if (artifact && !selection.Plan.UsesInputs.Contains(endpoint.Space, StringComparer.Ordinal))
                {
                    throw Error(IcFileErrorCode.DanglingReference, endpoint.Space);
                }

                bool selected = selection.Facts.ContainsKey(endpoint.Space);
                bool captured = request.Inputs.Any(input => input.SlotId == endpoint.Space);
                if (artifact && !declaration!.Required && selected && !captured)
                {
                    throw Error(IcFileErrorCode.InvalidField, endpoint.Space);
                }
                if (artifact && !declaration!.Required && !selected)
                {
                    continue;
                }

                string binding = artifact ? Input(endpoint.Space).BindingId : endpoint.Space;
                if (!Spaces.TryGetValue(binding, out AddressSpace? sourceSpace))
                {
                    throw Error(IcFileErrorCode.DanglingReference, endpoint.Space);
                }
                IcAddressedRange source = endpoint is IcEndpoint.WholeInput
                    ? new IcAddressedRange(binding, new ByteRange(0, sourceSpace.Length))
                    : Range(endpoint);
                IcAddressedRange placement = step.OverlayPlacements.TryGetValue(endpoint.Space, out IcEndpoint? at)
                    ? Range(at) : new IcAddressedRange(destination.Space, source.Range);
                if (!sourceSpace.Contains(source.Range) || placement.Space != destination.Space ||
                    placement.Range.Length != source.Range.Length || !destination.Range.Contains(placement.Range))
                {
                    throw Error(IcFileErrorCode.RegionOutsideParent, endpoint.Space);
                }

                slots.Add(new ExclusiveMergeSlot(endpoint.Space, binding, source.Range, placement.Range));
            }

            string id = step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}";
            Operations.Add(CompositionOperation.ExclusiveMerge(id, step.Sequence ?? NextOperationSequence(),
                destination.Space, slots, step.Overlap!.Value, step.Reason ?? selection.Plan.Id));
        }
    }
}
