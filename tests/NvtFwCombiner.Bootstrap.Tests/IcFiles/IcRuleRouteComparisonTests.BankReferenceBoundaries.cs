// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the lower capacity boundary of every AB Replace reference envelope.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets all eight AB Replace envelope layouts across A, B and Both selections.</summary>
    public static TheoryData<string, string, string, string> ShortBankReferences()
    {
        TheoryData<string, string, string, string> rows = [];
        foreach ((string routeId, string binding, string layout, string banks) in SourceEnvelopeCases().Where(static row => row.Banks != "none"))
        {
            rows.Add(routeId, binding, layout, banks);
        }
        Assert.Equal(12, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>A reference one byte below the declared layout capacity is refused before bank slicing.</summary>
        [Theory]
        [MemberData(nameof(ShortBankReferences), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void AbReplaceReferenceBelowCapacityIsRefusedByBothOwners(string routeId, string binding, string layout, string banks)
        {
            (IcRuleInventoryRoute _, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding, banks: banks);
            Assert.Equal(layout, rule.Layout.Id);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(routeId);
            int length = checked((int)rule.Layout.Size.Length!.Value - 1);
            int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
            IcResolvedInput referenceBinding = new("reference-base", "reference-base", length);
            IcResolvedInput source = new("bank-source", "ctrlram-source", 2);
            IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest([referenceBinding, source], [], []),
                new FirmwareArtifactPayload("reference-base", new byte[length]), referenceBinding,
                new TopologySelection(count, count == 1 ? "single" : "cascade", TopologySelectionSource.Requested, "ic-count"), []);

            InvalidDataException product = Assert.Throws<InvalidDataException>(() => Comparison.CompareBankReplace(catalog, identity, rule, extraLength: -1));
            IcFileError candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.StartsWith("Existing bank layout:", product.Message, StringComparison.Ordinal);
            Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, candidate.Subject);
        }
    }
}
