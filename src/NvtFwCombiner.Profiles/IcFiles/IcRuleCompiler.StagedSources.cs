// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        private ExternalProcessorStagedSourceBinding[] LowerStagedSources(
            IcExternalInvocation declaration, IcAddressedRange stage, IcAddressedRange[] writes)
        {
            if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && selection.Plan.UserMappings.IsEmpty &&
                selection.Layout.Banks.IsEmpty)
            {
                foreach (string slot in selection.Plan.UsesInputs.Where(slot =>
                    selection.Layout.Inputs[slot].Required && slot != selection.Plan.Initial.Input))
                {
                    if (!declaration.StagedSources.Any(binding => binding.From.Space == slot))
                    {
                        throw Error(IcFileErrorCode.MissingFact, "staged-sources." + slot);
                    }
                }
            }

            List<ExternalProcessorStagedSourceBinding> bindings = [];
            foreach ((IcEndpoint from, IcEndpoint to) in declaration.StagedSources)
            {
                IcAddressedRange source = Range(from);
                IcAddressedRange target = Range(to);
                if (Spaces[source.Space].Mutability != AddressSpaceMutability.Immutable ||
                    !Spaces[source.Space].Contains(source.Range) || target.Space != stage.Space ||
                    !stage.Range.Contains(target.Range) || source.Range.Length != target.Range.Length ||
                    !writes.Any(write => write.Space == target.Space && write.Range.Contains(target.Range)) ||
                    bindings.Any(binding => binding.FirmwareRange.Overlaps(target.Range)))
                {
                    throw Error(IcFileErrorCode.InvalidField, "staged-sources");
                }

                bindings.Add(new ExternalProcessorStagedSourceBinding(source.Space, source.Range, target.Range));
            }

            return [.. bindings];
        }
    }
}
