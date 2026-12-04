// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Recomputes published bank pins from their original fingerprint-only reference case.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Every published banks selection pins the fingerprint of its canonical V2 plan.</summary>
        [Fact]
        public void EveryPublishedBankFingerprintMatchesItsCanonicalV2Plan()
        {
            (IcPublishedRoute Route, IcCatalogSelectionDeclaration Selection)[] rows = [.. Comparison.Products.Catalog.PublishedRoutes
                .SelectMany(static route => route.Publication.Selections.Where(static selection => selection.Facts.ContainsKey("setting.banks"))
                    .Select(selection => (route, selection)))];
            Assert.NotEmpty(rows);

            Assert.All(rows, row =>
            {
                IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(Comparison.Products.Catalog,
                    row.Route.Publication.Axes.IcId, row.Selection.BindingId, row.Selection.Facts)).Value;
                string fingerprint = Comparison.WriteCanonicalBankFingerprint(row.Route.RouteId, rule);

                Assert.Equal(row.Selection.V2PlanFingerprint, fingerprint);
            });
        }
    }

    private string WriteCanonicalBankFingerprint(string routeId, IcRuleSelection rule)
    {
        // Perfect bank pins predate the valid-ILM/CRC execution reference introduced by 24ce7215c.
        // Only this declared fingerprint check uses the historical case; no processor success is claimed.
        byte[]? fingerprintOnlyReference = BuildHistoricalFingerprintOnlyBankReference(routeId, rule);
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest _,
            ImmutableArray<PlanDifference> _) = PrepareCanonicalBankComparison(products.Catalog, RouteIdentity(routeId), rule,
            0, false, out string blocker, fingerprintOnlyReference: fingerprintOnlyReference) ?? throw new InvalidDataException(blocker);
        string fingerprint = CompiledComposition.FingerprintRulePlan(prepared.Plan);
        output.WriteLine(routeId + " | banks=" + rule.Facts["setting.banks"].Text + " | v2-plan-fingerprint=" + fingerprint);
        return fingerprint;
    }

    private byte[]? BuildHistoricalFingerprintOnlyBankReference(string routeId, IcRuleSelection rule)
    {
        if (RouteIdentity(routeId).IcId is not ("NT51919" or "NT51929" or "NT51932"))
        {
            return null;
        }

        BankReplaceRouteBinding route = products.FindBankDefinition(routeId)
            ?? throw new InvalidDataException("No exact bank definition for the historical fingerprint-only case.");
        FirmwareImageMap map = route.Local.Map;
        FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId]
            .GetFirmwareFamily(route.Local.Route.ProfileId, route.Local.Route.ProfileVersion);
        Assert.True(TryBuildReference(family, map, checked((int)map.CapacityBytes), rule.Facts,
            out byte[] bytes, out string blocker), blocker);
        int count = checked((int)IcRuleSelector.ParseInteger(rule.Facts["ic-count"]));
        long diff = count == 1
            ? map.Regions.First(static region => region.RegionId == "fw-config-backup").Range.Start - 0x1000
            : map.Regions.First(static region => region.RegionId == "diff-ctrlram").Range.Start;
        bytes[0x702B] = checked((byte)count);
        WriteAddress(bytes, 0x7038, map.Regions.First(static region => region.RegionId == "fw-config-source").Range.Start);
        WriteAddress(bytes, 0x7164, 0x7200);
        WriteAddress(bytes, 0x7168, 0x8000);
        WriteAddress(bytes, 0x716C, diff);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x7120), count == 1 ? (ushort)0 : (ushort)0x13FF);

        // This reproduces the pre-24ce7215c case, whose ILM size and CRC are not valid for execution.
        return AssembleBankComparisonReference(route, bytes);
    }
}
