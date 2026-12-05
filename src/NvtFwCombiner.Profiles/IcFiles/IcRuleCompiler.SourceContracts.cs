// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleCompiler
{
    private sealed partial class Compilation
    {
        internal SourceEnvelopeExtent? Envelope { get; private set; }

        internal void AdmitSourceContracts()
        {
            IcSourceContracts.Validate(selection.Layout);
            IcSourceContracts.ValidatePlan(selection.Layout, selection.Plan);
            IcSourceEnvelope? declaration = selection.Layout.SourceEnvelope;
            SourceEnvelopeProfileBinding? binding = declaration?.Binding;
            if (binding is null && selection.Plan.Initial is
                { Length.LongestInputLength: true, Input: { } slot, Root: { } root } &&
                selection.Layout.Inputs[slot] is { Sizes.IsEmpty: false } input)
            {
                binding = new SourceEnvelopeProfileBinding(slot, selection.Layout.Id, root, false,
                    input.Sizes, CompositionIssueCodes.InputAddressSpaceLengthUnexpected);
            }
            if (binding is null)
            {
                return;
            }
            IcResolvedInput[] sources = [.. request.Inputs.Where(input => input.SlotId == binding.SourceSlotId)];
            if (sources.Length == 0 && binding.AllowsAbsentSource)
            {
                return;
            }

            if (sources is not [IcResolvedInput source] || source.Length <= 0)
            {
                throw Error(IcFileErrorCode.InvalidField, CompositionIssueCodes.InputAddressSpaceLengthMismatch);
            }

            long capacity = selection.Layout.Size.Length!.Value;
            // Output growth cannot supply the source coverage required by the
            // existing DP envelope contract.
            if (declaration is { Reference: false } && source.Length < capacity &&
                IcContractProjector.SourceEnvelopeViewIssues(selection, request.Inputs).Length > 0)
            {
                throw Error(IcFileErrorCode.InvalidCompilation, "profile.v2.plan.invalid-view");
            }
            // Fixed layouts retain their existing input-length admission. The
            // envelope here only records output growth caused by another input.
            if (declaration is null && source.Length != capacity)
            {
                return;
            }
            long outputLength = selection.Plan.Initial.Length is { LongestInputLength: true } extent
                ? ResolveExtent(extent) : source.Length;
            if (source.Length == capacity && outputLength == capacity)
            {
                return;
            }

            if ((declaration is { Reference: true } && source.Length < capacity) ||
                (declaration is { Reference: false } && source.Length != capacity && binding.ExpectedOuterLengths.Contains(source.Length)))
            {
                throw Error(IcFileErrorCode.InvalidField, CompositionIssueCodes.InputAddressSpaceLengthMismatch);
            }

            Envelope = new SourceEnvelopeExtent(binding.SourceSlotId, binding.RootRegionId,
                binding.LayoutTemplateMapId, capacity, outputLength,
                binding.ExpectedOuterLengths, binding.UnexpectedLengthIssueCode, source.Length);
        }

        private bool _sourceChecksLowered;

        // A runtime mapping request lowers these after postbuild admission. Compile calls this again
        // after the last step, so a plan without an integrity step keeps its source checks.
        internal void LowerSourceChecks()
        {
            if (_sourceChecksLowered)
            {
                return;
            }

            _sourceChecksLowered = true;
            int validationIndex = 0;
            foreach (IcSourceCheck check in selection.Layout.SourceChecks)
            {
                ByteRange target = selection.Layout.Regions[check.TargetRegion].Range;
                ExplicitMapping[] mappings = [.. request.Mappings.Where(mapping =>
                    mapping.TargetSpaceId == CompositionAddressSpaceIds.OutputImage && target.Overlaps(mapping.TargetRange))];
                if (mappings.Any(mapping => !target.Contains(mapping.TargetRange)))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, check.Mark, "source-checks.mapping"));
                }
                string[] bindings = [.. mappings.Select(static mapping => mapping.SourceBindingId).Distinct(StringComparer.Ordinal)];
                if (bindings.Length == 0)
                {
                    continue;
                }

                if (bindings is not [string binding] ||
                    request.Inputs.FirstOrDefault(input => input.BindingId == binding) is not { } source ||
                    source.SlotId != check.Input || source.Length < check.MinimumLength)
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, check.Mark, check.LengthIssueCode));
                }

                if (check.NonuniformRanges.Any(range => !mappings.Any(mapping => mapping.SourceRange == range)))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, check.Mark, "source-checks.mapping"));
                }

                Validations.Insert(validationIndex++, CompiledValidationRequirements.RejectUniformInputRanges(
                    "verify-dynamic-diffdlm-active-source-records", CompiledValidationSeverity.Error,
                    check.UniformIssueCode, binding, check.NonuniformRanges));
            }
        }

        private void AdmitDeclaredSourceValidation(V2RuntimeReferenceReplacePostbuildPolicy policy)
        {
            // The policy is an admission cross-check, never the source of the
            // IC validation. A missing declaration must not fall back to it.
            if (policy.SourceAddressSpaceId is not { } source)
            {
                return;
            }

            IcSourceCheck[] checks = [.. selection.Layout.SourceChecks.Where(check =>
                request.Inputs.Any(input => input.BindingId == source && input.SlotId == check.Input) &&
                check.UniformIssueCode == policy.UniformSourceIssueCode &&
                check.NonuniformRanges.SequenceEqual(policy.RequiredNonuniformSourceRanges))];
            if (checks.Length != 1 || !Validations.Any(validation =>
                validation.RuleId == "verify-dynamic-diffdlm-active-source-records"))
            {
                throw Error(IcFileErrorCode.InvalidField, "source-checks.host-policy-mismatch");
            }
        }
    }
}
