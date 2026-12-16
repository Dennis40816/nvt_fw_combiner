// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Empty preservation locations require a complete immutable copy proof.</summary>
public sealed partial class IcIntegrityPreservationTests
{
    /// <summary>Mirrors the Python Standard Merge refusal cases for both declared ICs.</summary>
    public static TheoryData<string, string> UnprovedStandardMergeCopies()
    {
        TheoryData<string, string> cases = [];
        string[] ics = ["nt51950", "nt51951"];
        string[] changes = ["missing-seed", "mutable-source", "scalar-write", "unproved-seed",
            "processor", "unconditional-writer", "bank", "rebase", "unproved-shared-seed", "seed-gap", "seed-overlap"];
        foreach (string ic in ics)
        {
            foreach (string change in changes)
            {
                cases.Add(ic, change);
            }
        }
        return cases;
    }

    /// <summary>Missing coverage and unsupported writers fail with the typed integrity refusal.</summary>
    [Theory]
    [MemberData(nameof(UnprovedStandardMergeCopies))]
    public void EmptyPreservationRejectsUnprovedStandardMergeCopies(string ic, string change)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(change);
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts facts = catalog.Ics["ic/" + ic + ".yaml"];
        string capacity = ic == "nt51951" ? "512k" : "256k";
        IcRuleBinding binding = facts.Bindings[ic + "-standard-merge-dp-perspective@" + ic + "-standard-merge-" + capacity];
        IcPlanBinding link = Assert.Single(binding.Plans);
        IcLayout layout = facts.Layouts[link.LayoutId];
        IcRule rule = catalog.Rules[binding.RuleId];
        IcRulePlan plan = rule.Plans[link.PlanId];
        IcStep seed = plan.Steps[0];
        IcStep footer = Assert.Single(plan.Post);
        IcRegion leaf = layout.Regions["tp-overlay"];
        int delta = change == "seed-gap" ? 1 : -1;

        plan = change switch
        {
            "missing-seed" => plan with { Steps = [.. plan.Steps.Skip(1)] },
            "mutable-source" => plan with
            {
                Steps = [seed with { From = seed.To }],
            },
            "scalar-write" => plan with
            {
                Steps = [seed with { Kind = IcStepKind.Transform }],
            },
            "unconditional-writer" => plan with { Post = [footer with { When = new IcWhen([]) }] },
            _ => plan,
        };
        layout = change switch
        {
            "seed-gap" or "seed-overlap" => layout with
            {
                Regions = layout.Regions.SetItem(leaf.Id, leaf with
                {
                    Range = new ByteRange(leaf.Range.Start + delta, leaf.Range.Length - delta),
                }),
            },
            "unproved-seed" or "unproved-shared-seed" => layout with
            {
                Inputs = layout.Inputs.SetItem("dp-input", layout.Inputs["dp-input"] with { Required = false }),
            },
            "bank" => layout with { Banks = [new IcBank("unproved-bank", 0)] },
            "rebase" => layout with
            {
                BankProcessing = [new IcBankProcessing("unproved-bank", binding.Id,
                    [new IcAddressRebase(seed.To!, 1, 0, true)], null)],
            },
            _ => layout,
        };
        catalog = change == "processor" ? catalog with
        {
            Invocations = catalog.Invocations.SetItem(footer.Run!, catalog.Invocations.Values.OfType<IcExternalInvocation>().First()),
        } : catalog;
        rule = rule with { Plans = rule.Plans.SetItem(plan.Id, plan) };
        rule = change == "unproved-shared-seed" ? rule with { Integrity = link.Integrity } : rule;
        link = change == "unproved-shared-seed" ? link with { Integrity = [] } : link;

        IcBindingException error = Assert.Throws<IcBindingException>(() =>
            IcRuleBinder.IntegrityLayout(layout, link with { LayoutId = layout.Id }, rule, facts, catalog.Invocations));

        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
        Assert.Equal("integrity.header-crc", error.Error.Subject);
    }
}
