// Copyright (c) 2026. All rights reserved.

using System.Text.Json;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed partial class IcV2OutputCaptureTests : IcRuleOutputFixture
{
    private readonly IcRuleComparisonProducts _products;
    // One sequential capture invocation owns these intermediate preparation facts.
    private readonly Dictionary<string, JsonElement> _baseBuilds = new(StringComparer.Ordinal);

    internal IcV2OutputCaptureTests(IcRuleComparisonProducts products)
    {
        _products = products;
    }
}
