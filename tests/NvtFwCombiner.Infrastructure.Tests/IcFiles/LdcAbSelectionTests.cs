// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Preserves the existing Desay restriction while LDC areas receive names.</summary>
public sealed class LdcAbSelectionTests
{
    /// <summary>Desay accepts either TP count without LDC and rejects a selected LDC.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DesayLdcSelectionRemainsUnavailable(int count)
    {
        IcTreeResourceFixture resources = new();
        IcRuleCatalog catalog = new IcBuiltInFirmwareSource(resources.Source()).Catalog.Require();
        Dictionary<string, IcFactValue> facts = new(StringComparer.Ordinal)
        {
            ["fields.nt51950-partial-family-ab-event-buffer"] = IcFactValue.String("desay"),
            ["tp-a-input"] = IcFactValue.String("selected"),
            ["tp-ic-count"] = IcFactValue.Integer(count),
        };
        const string binding = "nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay";
        _ = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51951", binding, facts));
        facts["ldc-input"] = IcFactValue.String("selected");

        IcFileError error = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(
            IcRuleSelector.Select(catalog, "NT51951", binding, facts)).Error;

        Assert.Equal(IcFileErrorCode.NoVariant, error.Code);
    }
}
