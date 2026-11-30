// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.SavedRules;

internal static partial class SavedRuleBinder
{
    // The base supplies an explicit initializer and naming declaration, never
    // its checks or slot normalization. User-check owns warning/failure policy.
    // This remains source binding; the existing IC compiler is the sole lowerer.
    internal static IcRuleSelection PrepareRunSelection(BoundSavedRule saved, IcRuleSelection basis)
    {
        ImmutableDictionary<string, IcInput> inputs = saved.Document.Inputs.ToImmutableDictionary(
            static input => input.Id, input => basis.Layout.Inputs[input.Id] with
            {
                Kind = "source",
                Required = true,
                Sizes = [],
                ContainerSizes = [],
                MinimumLength = null,
                MaximumLength = null,
                Padding = null,
                TooShort = "reject",
                TooLong = "reject",
                MinimumCount = 1,
                MaximumCount = 1,
            }, StringComparer.Ordinal);
        IcRulePlan plan = basis.Plan with
        {
            UsesInputs = [.. saved.Document.Inputs.Select(static input => input.Id)],
            UserMappings = [],
            Pre = UserSteps(saved.Document.Pre),
            Steps = UserSteps(saved.Document.Steps),
            Post = UserSteps(saved.Document.Post),
        };
        ImmutableDictionary<string, IcFactValue>.Builder facts = basis.Facts.ToBuilder();
        foreach (SavedRuleInput input in saved.Document.Inputs)
        {
            facts[input.Id] = IcFactValue.String("present");
        }
        return basis with
        {
            Plan = plan,
            LaterWriteWins = true,
            Facts = facts.ToImmutable(),
            // Successful Bind already classified every retained layout diagnostic
            // as a user warning. Its notices remain on the resolved run result.
            Layout = basis.Layout with { Inputs = inputs, RegionIssues = [] },
        };
    }

    private static ImmutableArray<IcStep> UserSteps(ImmutableArray<SavedRuleStep> steps)
    {
        return [.. steps.OfType<SavedRuleStep.BuiltIn>().Select(static step => step.Declaration with
        {
            // The owner's user-rule policy is later-write-wins. Domain still
            // checks named half-open ranges; user-check reports every overlap.
            Overlap = step.Declaration.Kind is IcStepKind.Copy or IcStepKind.Replace or IcStepKind.Fill or IcStepKind.Patch or IcStepKind.Transform
                ? OverlapPolicy.ReplaceExisting : step.Declaration.Overlap,
        })];
    }
}
