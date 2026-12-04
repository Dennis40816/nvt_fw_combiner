// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Extends delivered-bundle coverage using the existing V2 oracle and delivery comparer.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private async Task<JsonObject> AssertG5WorkflowDeliveryAsync(TempWorkspace workspace, string workflow,
        string[] options, bool automatic)
    {
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        JsonObject expected = automatic
            ? await BuildAutomaticWorkflowDeliveryAsync(v2, workspace, "v2", workflow, options)
            : await BuildWorkflowDeliveryAsync(v2, workspace, "v2", workflow, options);
        JsonObject actual = automatic
            ? await BuildAutomaticWorkflowDeliveryAsync(current, workspace, "ic", workflow, options)
            : await BuildWorkflowDeliveryAsync(current, workspace, "ic", workflow, options);

        Assert.Equal(Path.GetFileName(expected["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()),
            Path.GetFileName(actual["BundleDelivery"]!["ResolvedDirectory"]!.GetValue<string>()));
        AssertReportProjectionEqual(expected, actual);
        AssertDeliveredBundlesEqual(expected, actual);
        return actual;
    }
}
