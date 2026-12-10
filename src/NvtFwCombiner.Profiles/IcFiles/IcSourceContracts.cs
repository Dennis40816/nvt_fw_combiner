// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcSourceEnvelope(SourceEnvelopeProfileBinding Binding, bool Reference, SourceMark Mark);

internal sealed record IcSourceCheck(
    string Input, string TargetRegion, long MinimumLength,
    ImmutableArray<ByteRange> NonuniformRanges, string LengthIssueCode, string UniformIssueCode, SourceMark Mark);

// Owns source declarations and their admission. Domain retains checked geometry and executable validation.
internal static class IcSourceContracts
{
    internal static long? MetadataSourceTemplateLength(string layoutId, IcSourceEnvelope? envelope, string space, long? capacity)
    {
        return layoutId is "nt51950-standard-merge-256k" or "nt51951-standard-merge-512k" &&
            envelope is { Reference: false } && envelope.Binding.SourceSlotId == space ? capacity : null;
    }

    internal static bool UsesCapacityFreeStandardMerge(IcRuleSelection selection)
    {
        return selection.Plan.Kind == ExperienceIds.StandardMerge &&
            selection.Ic.IcIds.Any(static id => id is "NT51950" or "NT51951");
    }

    internal static ByteRange SourceReadRange(IcRuleSelection selection, string space, ByteRange range, long sourceLength)
    {
        return UsesCapacityFreeStandardMerge(selection) && space == selection.Plan.Initial.Input
            ? ByteRange.FromStartEndExclusive(range.Start, Math.Min(range.EndExclusive, sourceLength))
            : range;
    }

    internal static IcSourceEnvelope? Envelope(YamlNode layout)
    {
        if (Optional(layout, "source-envelope") is not { } node)
        {
            return null;
        }

        if (Text(node, "coverage") != "declared-ranges")
        {
            throw Error(node, IcFileErrorCode.InvalidField, "source-envelope.coverage");
        }
        try
        {
            SourceEnvelopeProfileBinding binding = new(Text(node, "input"), Text(node, "template-map"),
                Text(node, "root-region"), Text(node, "when-absent") == "resolved-map",
                [.. Items(node, "expected-lengths").Select(Hex)], Text(node, "warning-code"));
            return new IcSourceEnvelope(binding, Text(node, "kind") == "reference", node.Mark);
        }
        catch (ArgumentException)
        {
            throw Error(node, IcFileErrorCode.InvalidField, "source-envelope");
        }
    }

    internal static ImmutableArray<IcSourceCheck> Checks(YamlNode layout)
    {
        return [.. Items(layout, "source-checks").Select(node =>
        {
            long minimum = Hex(Required(node, "minimum-length"));
            ImmutableArray<ByteRange> ranges = [.. Items(node, "nonuniform-ranges").Select(item =>
                IcRuleBinder.AddressedRange(item).Space == Text(node, "input")
                    ? IcRuleBinder.AddressedRange(item).Range
                    : throw Error(item, IcFileErrorCode.InvalidField, "source-checks.space"))];
            if (minimum <= 0 || ranges.Any(range => range.EndExclusive > minimum))
            {
                throw Error(node, IcFileErrorCode.InvalidField, "source-checks.minimum-length");
            }

            try
            {
                CompiledUniformInputRangeValidation uniform = CompiledValidationRequirements.RejectUniformInputRanges(
                    "verify-dynamic-diffdlm-active-source-records", CompiledValidationSeverity.Error,
                    Text(node, "uniform-issue-code"), Text(node, "input"), ranges);
                return new IcSourceCheck(Text(node, "input"), Text(node, "target-region"), minimum, [.. uniform.Ranges],
                    Text(node, "length-issue-code"), uniform.IssueCode, node.Mark);
            }
            catch (ArgumentException)
            {
                throw Error(node, IcFileErrorCode.InvalidField, "source-checks.nonuniform-ranges");
            }
        })];
    }

    internal static void ValidatePlan(IcLayout layout, IcRulePlan plan)
    {
        if (layout.SourceEnvelope is { } envelope)
        {
            bool valid = envelope.Reference
                ? plan.Kind == ExperienceIds.CtrlRamReplace && plan.Initial.Kind == IcInitialKind.Clone &&
                    plan.Initial.Input == envelope.Binding.SourceSlotId
                : (plan.Kind is ExperienceIds.StandardMerge or ExperienceIds.AbMerge) &&
                    plan.Initial.Kind == IcInitialKind.Blank && plan.Initial.Input == envelope.Binding.SourceSlotId &&
                    plan.Initial.Root == envelope.Binding.RootRegionId && plan.Initial.SizeWithoutSource is not null;
            if (!valid)
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, envelope.Mark, "source-envelope.initial"));
            }
        }

        if (layout.SourceChecks.Any(check => plan.Kind != ExperienceIds.CtrlRamReplace ||
            !plan.UserMappings.Any(mapping => mapping.Input == check.Input && mapping.AllowedRegions.Contains(check.TargetRegion, StringComparer.Ordinal))))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, layout.Mark, "source-checks.mapping-policy"));
        }
    }

    internal static void Validate(IcLayout layout)
    {
        if (layout.SourceEnvelope is { } envelope)
        {
            SourceEnvelopeProfileBinding binding = envelope.Binding;
            if (!layout.Inputs.TryGetValue(binding.SourceSlotId, out IcInput? input) ||
                layout.Size.Length is not { } capacity ||
                !layout.Regions.TryGetValue(binding.RootRegionId, out IcRegion? root) ||
                root.Parent is not null || root.Range.Start != 0 || root.Range.EndExclusive > capacity ||
                input.Padding is not null || binding.AllowsAbsentSource == input.Required ||
                (!envelope.Reference && root.Range.EndExclusive != capacity))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, envelope.Mark, "source-envelope"));
            }
        }

        HashSet<(string Input, string TargetRegion)> keys = [];
        foreach (IcSourceCheck check in layout.SourceChecks)
        {
            if (!keys.Add((check.Input, check.TargetRegion)))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DuplicateId, check.Mark, "source-checks"));
            }

            if (!layout.Inputs.ContainsKey(check.Input) ||
                !layout.Regions.TryGetValue(check.TargetRegion, out IcRegion? region) ||
                region.Owner != "tp" || region.Kind != "ctrlram")
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, check.Mark, "source-checks"));
            }
        }
    }

    internal static SourceEnvelopeExtent? ResolveEnvelope(IcRuleSelection selection, IcRuleCompileRequest request)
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
            return null;
        }
        IcResolvedInput[] sources = [.. request.Inputs.Where(input => input.SlotId == binding.SourceSlotId)];
        if (sources.Length == 0 && binding.AllowsAbsentSource)
        {
            return null;
        }

        if (sources is not [IcResolvedInput source] || source.Length <= 0)
        {
            throw Refusal(selection, IcFileErrorCode.InvalidField, CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        }

        long capacity = selection.Layout.Size.Length!.Value;
        // Source reads and output writes retain their distinct extents.
        if (declaration is { Reference: false } && source.Length < capacity &&
            IcContractProjector.SourceEnvelopeViewIssues(selection, request.Inputs).Length > 0)
        {
            throw Refusal(selection, IcFileErrorCode.InvalidCompilation, "profile.v2.plan.invalid-view");
        }
        // Fixed layouts retain their existing input-length admission. The
        // envelope here only records output growth caused by another input.
        if (declaration is null && source.Length != capacity)
        {
            return null;
        }
        long outputLength = selection.Plan.Initial.Length is { LongestInputLength: true }
            ? IcRuleInputGeometry.LongestCapturedInputLength(selection, request.Inputs) : source.Length;
        return source.Length == capacity && outputLength == capacity
            ? null
            : (declaration is { Reference: true } && source.Length < capacity) ||
            (declaration is { Reference: false } && !UsesCapacityFreeStandardMerge(selection) &&
                source.Length != capacity && binding.ExpectedOuterLengths.Contains(source.Length))
            ? throw Refusal(selection, IcFileErrorCode.InvalidField, CompositionIssueCodes.InputAddressSpaceLengthMismatch)
            : new SourceEnvelopeExtent(binding.SourceSlotId, binding.RootRegionId,
                binding.LayoutTemplateMapId, capacity, outputLength,
                binding.ExpectedOuterLengths, binding.UnexpectedLengthIssueCode, source.Length);
    }

    internal static void LowerChecks(IcRuleSelection selection, IcRuleCompileRequest request,
        List<CompiledValidationRequirement> validations)
    {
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

            validations.Insert(validationIndex++, CompiledValidationRequirements.RejectUniformInputRanges(
                "verify-dynamic-diffdlm-active-source-records", CompiledValidationSeverity.Error,
                check.UniformIssueCode, binding, check.NonuniformRanges));
        }
    }

    internal static void AdmitHostPolicy(IcRuleSelection selection, IcRuleCompileRequest request,
        V2RuntimeReferenceReplacePostbuildPolicy policy, List<CompiledValidationRequirement> validations)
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
        if (checks.Length != 1 || !validations.Any(validation =>
            validation.RuleId == "verify-dynamic-diffdlm-active-source-records"))
        {
            throw Refusal(selection, IcFileErrorCode.InvalidField, "source-checks.host-policy-mismatch");
        }
    }

    private static IcBindingException Refusal(IcRuleSelection selection, IcFileErrorCode code, string subject)
    {
        return new IcBindingException(new IcFileError(code, selection.Plan.Mark, subject));
    }
}
