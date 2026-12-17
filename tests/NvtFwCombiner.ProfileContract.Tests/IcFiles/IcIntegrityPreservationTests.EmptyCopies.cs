// Copyright (c) 2026. All rights reserved.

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
            "processor", "unconditional-writer", "bank", "rebase", "unproved-shared-seed"];
        foreach (string ic in ics)
        {
            foreach (string change in changes)
            {
                cases.Add(ic, change);
            }
        }
        return cases;
    }

    /// <summary>A required unconditional replace copy is proved only behind the DP base copy.</summary>
    [Fact]
    public void EmptyPreservationRejectsRequiredReplaceCopyAfterExclusiveStep()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcFacts facts = catalog.Ics["ic/nt51951.yaml"];
        IcRuleBinding binding = facts.Bindings["nt51951-standard-merge-dp-perspective@nt51951-standard-merge-256k"];
        IcPlanBinding link = Assert.Single(binding.Plans);
        IcLayout layout = facts.Layouts[link.LayoutId];
        IcRule rule = catalog.Rules[binding.RuleId];
        IcRulePlan plan = rule.Plans[link.PlanId];
        IcStep exclusive = Assert.Single(plan.Steps);
        Assert.Equal(IcStepKind.Overlay, exclusive.Kind);
        _ = IcRuleBinder.IntegrityLayout(layout, link with { LayoutId = layout.Id }, rule, facts, catalog.Invocations);
        IcStep replace = rule.Plans["standard-merge-for-nt51950-standard-merge-256k"].Steps[1];
        rule = rule with { Plans = rule.Plans.SetItem(plan.Id, plan with { Steps = [exclusive, replace] }) };

        IcBindingException error = Assert.Throws<IcBindingException>(() =>
            IcRuleBinder.IntegrityLayout(layout, link with { LayoutId = layout.Id }, rule, facts, catalog.Invocations));

        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
        Assert.Equal("integrity.header-crc", error.Error.Subject);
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
        IcRuleBinding binding = facts.Bindings[ic + "-standard-merge-dp-perspective@" + ic + "-standard-merge-256k"];
        IcPlanBinding link = Assert.Single(binding.Plans);
        IcLayout layout = facts.Layouts[link.LayoutId];
        IcRule rule = catalog.Rules[binding.RuleId];
        IcRulePlan plan = rule.Plans[link.PlanId];
        IcStep seed = plan.Steps[0];
        Assert.Empty(plan.Post);
        string footerRun = layout.Integrity.First(static item => item.Run is not null).Run!;

        plan = change switch
        {
            "missing-seed" => plan with { Steps = [.. plan.Steps.Skip(1)] },
            "mutable-source" => plan with
            {
                Steps = [seed.Kind == IcStepKind.Overlay
                    ? seed with { OverlaySources = seed.OverlaySources.SetItem(0, seed.To!) }
                    : seed with { From = seed.To }],
            },
            "scalar-write" => plan with
            {
                Steps = [seed with { Kind = IcStepKind.Transform }],
            },
            "unconditional-writer" => plan with { Post = [seed with { Kind = IcStepKind.Integrity }] },
            _ => plan,
        };
        layout = change switch
        {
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
            Invocations = catalog.Invocations.SetItem(footerRun, catalog.Invocations.Values.OfType<IcExternalInvocation>().First()),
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
