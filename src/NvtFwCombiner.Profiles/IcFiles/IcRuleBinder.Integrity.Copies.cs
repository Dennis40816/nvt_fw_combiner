// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleBinder
{
    // Empty Standard Merge locations need a complete immutable seed and overlay
    // proof. Other shared rules retain their logical mapping or bank-local stage proof.
    private static void ProveEmptyPreservation(IcLayout layout, IcRulePlan? plan, IcIntegrity preservation,
        IReadOnlyDictionary<string, IcInvocation>? invocations)
    {
        if (layout.Size.Length is not { } length || plan is not { Kind: ExperienceIds.StandardMerge } ||
            layout.SourceEnvelope is not { Reference: false } envelope ||
            !layout.Banks.IsEmpty || !layout.BankProcessing.IsEmpty || layout.Recompute is not null ||
            !layout.Checks.IsEmpty || !preservation.ProcessorStages.IsEmpty ||
            !plan.UserMappings.IsEmpty || !plan.OptionDefaults.IsEmpty ||
            plan.Pre.Any(static step => step.Kind != IcStepKind.CheckNonUniform) ||
            plan.Steps is not [IcStep seed, IcStep overlay])
        {
            throw ErrorAt(layout, preservation.Id);
        }

        ProvePreservedCopy(layout, seed, preservation);
        ProvePreservedCopy(layout, overlay, preservation);
        ByteRange output = new(0, length);
        IcAddressedRange seedSource = IcRuleRanges.Resolve(layout, seed.From!);
        IcAddressedRange overlaySource = IcRuleRanges.Resolve(layout, overlay.From!);
        IcAddressedRange overlayTarget = IcRuleRanges.Resolve(layout, overlay.To!);
        string[] sources = [seedSource.Space, overlaySource.Space];
        if (seed.From is not IcEndpoint.Region { Offset: 0, Length: null } from ||
            seed.To is not IcEndpoint.Region { Offset: 0, Length: null } to ||
            from.RegionId != envelope.Binding.RootRegionId || to.RegionId != from.RegionId ||
            seedSource.Space != envelope.Binding.SourceSlotId || seedSource.Range != output ||
            seed.Overlap != OverlapPolicy.Reject || overlay.Overlap != OverlapPolicy.ReplaceExisting ||
            overlaySource.Space == seedSource.Space || !output.Contains(overlayTarget.Range) ||
            !IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(layout.Inputs[overlaySource.Space], overlay.Mark)
                .Contains(overlaySource.Range) ||
            !preservation.Sources.Order(StringComparer.Ordinal).SequenceEqual(
                sources.Order(StringComparer.Ordinal)))
        {
            throw ErrorAt(layout, preservation.Id);
        }

        ProveOptionalFooter(layout, plan, preservation.Id, invocations);
    }

    private static void ProvePreservedCopy(IcLayout layout, IcStep step, IcIntegrity preservation)
    {
        if (step.Kind != IcStepKind.Copy || !step.When.Conditions.IsEmpty ||
            step.From is not { } from || step.To is not { Space: CompositionAddressSpaceIds.OutputImage } to ||
            !layout.Inputs.TryGetValue(from.Space, out IcInput? input) || !input.Required ||
            input.Padding is not null || !preservation.Sources.Contains(from.Space, StringComparer.Ordinal) ||
            IcRuleRanges.Resolve(layout, from).Range.Length != IcRuleRanges.Resolve(layout, to).Range.Length)
        {
            throw ErrorAt(layout, preservation.Id);
        }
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
