// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcSourceEnvelope(SourceEnvelopeProfileBinding Binding, bool Reference, SourceMark Mark);

internal sealed record IcSourceCheck(
    string Input, string TargetRegion, long MinimumLength,
    ImmutableArray<ByteRange> NonuniformRanges, string LengthIssueCode, string UniformIssueCode, SourceMark Mark);

// Source syntax only. Domain retains checked geometry and executable validation.
internal static class IcSourceContracts
{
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
}
