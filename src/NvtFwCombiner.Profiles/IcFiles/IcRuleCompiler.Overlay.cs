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
                if (!selection.Layout.Inputs.TryGetValue(endpoint.Space, out IcInput? declaration) ||
                    !selection.Plan.UsesInputs.Contains(endpoint.Space, StringComparer.Ordinal))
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
                IcAddressedRange source = endpoint is IcEndpoint.WholeInput
                    ? new IcAddressedRange(input.BindingId, new ByteRange(0, input.Length))
                    : Range(endpoint);
                if (!Spaces[input.BindingId].Contains(source.Range) || !destination.Range.Contains(source.Range))
                {
                    throw Error(IcFileErrorCode.RegionOutsideParent, endpoint.Space);
                }

                slots.Add(new ExclusiveMergeSlot(endpoint.Space, input.BindingId, source.Range, source.Range));
            }

            string id = step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}";
            Operations.Add(CompositionOperation.ExclusiveMerge(id, step.Sequence ?? NextOperationSequence(),
                destination.Space, slots, step.Overlap!.Value, step.Reason ?? selection.Plan.Id));
        }
    }
}
