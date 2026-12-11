// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleBinder
{
    // Empty locations retain immutable input provenance through the overlay and bounded optional copies.
    // This does not claim CRC correctness or assign header locations.
    private static void ProveEmptyPreservation(IcLayout layout, IcRulePlan? plan, IcIntegrity preservation,
        IReadOnlyDictionary<string, IcInvocation>? invocations)
    {
        if (layout.Size.Length is not { } length || plan is not { Kind: ExperienceIds.StandardMerge } ||
            layout.SourceEnvelope is { Reference: true } ||
            !layout.Banks.IsEmpty || !layout.BankProcessing.IsEmpty || layout.Recompute is not null ||
            !layout.Checks.IsEmpty || !preservation.ProcessorStages.IsEmpty ||
            !plan.UserMappings.IsEmpty || !plan.OptionDefaults.IsEmpty ||
            plan.Initial is not
            {
                Kind: IcInitialKind.Blank, Fill: 0xFF, Length.LongestInputLength: true,
                Input: { } seed, Root: { } root
            } ||
            !layout.Inputs.TryGetValue(seed, out IcInput? seedInput) || !seedInput.Required ||
            plan.Pre.Any(static step => step.Kind != IcStepKind.CheckNonUniform) ||
            plan.Steps is not [IcStep { Kind: IcStepKind.Overlay } overlay, ..] ||
            !overlay.When.Conditions.IsEmpty || !overlay.FromFields.IsEmpty ||
            overlay.Overlap != OverlapPolicy.Reject ||
            overlay.To is not IcEndpoint.Region { Space: CompositionAddressSpaceIds.OutputImage, Offset: 0, Length: null } target ||
            target.RegionId != root ||
            IcRuleRanges.Resolve(layout, target).Range != new ByteRange(0, length) ||
            overlay.OverlaySources.Count(endpoint => endpoint is IcEndpoint.WholeInput &&
                endpoint.Space == seed) != 1 ||
            !preservation.Sources.Order(StringComparer.Ordinal).SequenceEqual(
                overlay.OverlaySources.Select(static source => source.Space)
                    .Concat(plan.Steps.Skip(1).Select(static step => step.From?.Space ?? string.Empty))
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)))
        {
            throw ErrorAt(layout, preservation.Id);
        }

        foreach (IcEndpoint source in overlay.OverlaySources)
        {
            if (!layout.Inputs.TryGetValue(source.Space, out IcInput? input) ||
                input.Padding is not null || !plan.UsesInputs.Contains(source.Space, StringComparer.Ordinal))
            {
                throw ErrorAt(layout, preservation.Id);
            }
            AddressSpace declared = IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, source.Mark);
            ByteRange range = source is IcEndpoint.WholeInput ? new ByteRange(0, declared.Length)
                : IcRuleRanges.Resolve(layout, source).Range;
            if (!declared.Contains(range) ||
                (source is not IcEndpoint.WholeInput && !new ByteRange(0, length).Contains(range)))
            {
                throw ErrorAt(layout, preservation.Id);
            }
        }

        foreach (IcStep copy in plan.Steps.Skip(1))
        {
            if (copy.Kind != IcStepKind.Copy || copy.Overlap != OverlapPolicy.ReplaceExisting ||
                copy.From is not { } source || copy.To is not { Space: CompositionAddressSpaceIds.OutputImage } destination ||
                !layout.Inputs.TryGetValue(source.Space, out IcInput? input) || input.Required || input.MinimumCount != 0 ||
                input.Padding is not null || !plan.UsesInputs.Contains(source.Space, StringComparer.Ordinal) ||
                !copy.When.Conditions.Any(condition => condition is WhenCondition<IcFactValue>.Present present && present.FactId == source.Space) ||
                copy.When.Conditions.Any(condition => condition switch
                {
                    WhenCondition<IcFactValue>.Present present => present.FactId != source.Space,
                    WhenCondition<IcFactValue>.EqualTo equal => equal.FactId == source.Space,
                    _ => true,
                }))
            {
                throw ErrorAt(layout, preservation.Id);
            }
            ByteRange from = IcRuleRanges.Resolve(layout, source).Range;
            ByteRange to = IcRuleRanges.Resolve(layout, destination).Range;
            AddressSpace declared = IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, source.Mark);
            if (!declared.Contains(from) || from.Length != to.Length || !new ByteRange(0, length).Contains(to) ||
                preservation.ReadLocations.Concat(preservation.WriteLocations).Any(location =>
                    location.Space == CompositionAddressSpaceIds.OutputImage && location.Range.Overlaps(to)))
            {
                throw ErrorAt(layout, preservation.Id);
            }
        }

        ProveOptionalFooter(layout, plan, preservation.Id, invocations);
    }

    private static void ProveOptionalFooter(IcLayout layout, IcRulePlan plan, string id,
        IReadOnlyDictionary<string, IcInvocation>? invocations)
    {
        if (plan.Post is not [IcStep { Kind: IcStepKind.Integrity, Run: { } run } footer] ||
            footer.When.Conditions is not [WhenCondition<IcFactValue>.EqualTo condition] ||
            condition.Expected != IcFactValue.Boolean(true) ||
            plan.Settings is not [IcSetting { Type: "boolean", Default: { } value } setting] ||
            value != IcFactValue.Boolean(false) || condition.FactId != "setting." + setting.Id ||
            invocations is null || !invocations.TryGetValue(run, out IcInvocation? invocation) ||
            invocation is not IcFooterInvocation || !layout.Integrity.Any(item => item.Run == run) ||
            layout.Integrity.Any(item => item.Run is not null && item.Run != run))
        {
            throw ErrorAt(layout, id);
        }
    }
}
