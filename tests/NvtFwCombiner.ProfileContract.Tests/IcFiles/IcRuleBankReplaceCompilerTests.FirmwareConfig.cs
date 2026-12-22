// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Retains exact native FWConfig geometry when bank-local declarations change.</summary>
public sealed partial class IcRuleBankReplaceCompilerTests
{
    /// <summary>Changing both declared lengths with valid adjacent partitions cannot expand the native copy contract.</summary>
    [Theory]
    [InlineData("NT51950", 1, "nt51950-ab-merge-512k")]
    [InlineData("NT51950", 2, "nt51950-ab-merge-1024k")]
    [InlineData("NT51951", 1, "nt51951-ab-merge-1024k")]
    [InlineData("NT51951", 2, "nt51951-ab-merge-1024k")]
    public void PartialBanksRejectEqualUnsupportedFirmwareConfigLengths(string ic, int count, string map)
    {
        ArgumentNullException.ThrowIfNull(ic);
        ArgumentNullException.ThrowIfNull(map);

        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, $"ab-replace@{map}@{count}-ic", count);
        IcBankReplaceCompileRequest request = PartialRequest(catalog, selection, count);
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", request.Topology);
        IcRegion source = local.Layout.Regions["fw-config-source"];
        IcRegion backup = local.Layout.Regions["fw-config-backup"];
        IcRegion sourceGap = Assert.Single(local.Layout.Regions.Values, region =>
            region.Parent == source.Parent && region.Range.Start == source.Range.EndExclusive);
        IcRegion backupGap = Assert.Single(local.Layout.Regions.Values, region =>
            region.Parent == backup.Parent && region.Range.Start == backup.Range.EndExclusive);
        // Mutate the raw declaration so selection applies binding-scoped integrity exactly once.
        IcLayout declaredLayout = local.Ic.Layouts[local.Layout.Id];
        IcLayout layout = declaredLayout with
        {
            Regions = declaredLayout.Regions
                .SetItem(source.Id, source with { Range = new ByteRange(source.Range.Start, 0x800) })
                .SetItem(backup.Id, backup with { Range = new ByteRange(backup.Range.Start, 0x800) })
                .SetItem(sourceGap.Id, sourceGap with { Range = new ByteRange(sourceGap.Range.Start + 0x80, sourceGap.Range.Length - 0x80) })
                .SetItem(backupGap.Id, backupGap with { Range = new ByteRange(backupGap.Range.Start + 0x80, backupGap.Range.Length - 0x80) }),
        };
        catalog = catalog with
        {
            Ics = catalog.Ics.SetItem(local.Ic.SourcePath, local.Ic with
            {
                Layouts = local.Ic.Layouts.SetItem(layout.Id, layout),
            }),
        };
        selection = selection with { Ic = catalog.Ics[local.Ic.SourcePath] };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request),
            IcFileErrorCode.UnsupportedPlan);

        Assert.Equal("partial bank-local native contract", error.Subject);
        IcFileError inspection = IcFileAssertions.Failure(
            IcRuleCompiler.InspectBankReplaceReference(catalog, selection, request.Reference, out bool trusted), IcFileErrorCode.UnsupportedPlan);
        Assert.Equal(error.Subject, inspection.Subject);
        Assert.False(trusted);
    }
}
