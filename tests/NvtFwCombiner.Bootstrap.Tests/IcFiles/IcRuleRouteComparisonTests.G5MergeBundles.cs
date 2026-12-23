// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends complete bundle delivery comparisons to every retained Standard and Customized Merge route.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {

    }

    /// <summary>Gets both folder intents for every retained Customized Merge route from the existing V2 policy.</summary>
    public static TheoryData<string, bool> G5GeneralMergeBundleCases()
    {
        TheoryData<string, bool> rows = [];
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes
            .Where(static route => route.Identity.WorkflowId == ExperienceIds.GeneralMerge))
        {
            rows.Add(route.Identity.IcId, false);
            rows.Add(route.Identity.IcId, true);
        }
        Assert.Equal(20, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>Synthetic General mappings retain all V2 names, copied sources, bytes and receipt fields.</summary>
        [Theory]
        [MemberData(nameof(G5GeneralMergeBundleCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public async Task G5GeneralMergeBundlesMatchV2Async(string ic, bool automatic)
        {
            ArgumentNullException.ThrowIfNull(ic);
            using var workspace = TempWorkspace.Create("g5-customized-merge-bundle");
            string[] options = [.. RemainingDeliveryArguments(workspace, ExperienceIds.GeneralMerge, ic, ""), "--fill", "0x00"];
            var inputs = Directory.EnumerateFiles(workspace.Root, "*.bin", SearchOption.AllDirectories)
                .ToDictionary(static path => path, IcRuleGoldenExecutionTests.ReadPath, StringComparer.Ordinal);
            Comparison.CapturedOutput.WriteLine($"synthetic mappings, not Golden | {ic} | automatic={automatic}");

            CompositionHostServices host = await Comparison.CtrlRamHostAsync();
            (JsonObject report, ResolvedCapability publication) = automatic
                ? await BuildAutomaticWorkflowDeliveryAsync(host, workspace, "ic", ExperienceIds.GeneralMerge, options)
                : await BuildWorkflowDeliveryAsync(host, workspace, "ic", ExperienceIds.GeneralMerge, options);
            JsonObject expected = StoredGeneralMergeExpectations.Get(nameof(G5GeneralMergeBundlesMatchV2Async),
                $"ic={ic};automatic={automatic.ToString().ToLowerInvariant()}");
            IcStoredGeneralMergeDeliveryExpectations.AssertReport(expected, report, publication);
            IcStoredGeneralMergeDeliveryExpectations.AssertBundle(expected, report);

            Assert.All(inputs, pair => GoldenAssert.AssertEqualsGolden(pair.Value, IcRuleGoldenExecutionTests.ReadPath(pair.Key)));
        }
    }
}
