// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private void AppendWholeInputOverlay(IcStep step)
        {
            // Only the whole selected file form is lowered here. Metadata-derived
            // or fixed-window overlay forms retain their explicit refusal.
            if (step.OverlaySources is not [IcEndpoint.WholeInput whole] || !step.FromFields.IsEmpty ||
                step.To is not IcEndpoint.Region { Space: CompositionAddressSpaceIds.OutputImage, Length: null } target)
            {
                throw Error(IcFileErrorCode.UnsupportedStepKind, step.Kind.ToString());
            }
            if (!selection.Layout.Inputs.TryGetValue(whole.Space, out IcInput? declaration))
            {
                throw Error(IcFileErrorCode.DanglingReference, whole.Space);
            }
            if (!declaration.Required && !request.Inputs.Any(input => input.SlotId == whole.Space))
            {
                return;
            }

            IcResolvedInput input = Input(whole.Space);
            // The existing range owner checks the actual length against the
            // destination region's capacity; no window clips the selected file.
            IcAddressedRange capacity = Range(target);
            ByteRange destinationRange = new(capacity.Range.Start, input.Length);
            if (!capacity.Range.Contains(destinationRange))
            {
                throw Error(IcFileErrorCode.RegionOutsideParent, target.RegionId);
            }
            IcAddressedRange destination = capacity with { Range = destinationRange };
            ByteRange source = new(0, input.Length);
            string id = step.Id ?? $"step-{Operations.Count.ToString(CultureInfo.InvariantCulture)}";
            Operations.Add(CompositionOperation.ExclusiveMerge(id, step.Sequence ?? NextOperationSequence(),
                destination.Space,
                [new ExclusiveMergeSlot("current-output", destination.Space, destination.Range, destination.Range),
                 new ExclusiveMergeSlot("selected-input", input.BindingId, source, destination.Range)],
                step.Overlap!.Value, step.Reason ?? selection.Plan.Id));
        }
    }
}
