// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the published IC bank path against V2's outer address admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>A corrupted B address is refused for every bank choice, including A-only.</summary>
        [Theory]
        [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseBankCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
        public void ReferenceBaseCompilersRejectBrokenBankAddress(string file, string layoutId, string banks)
        {
            (IcPublishedRoute publication, _, IcRuleSelection selection) = Assert.Single(
                IcMetadataComparisonFixture.ReferenceBaseSelections(Comparison.Products.Catalog, file, layoutId),
                row => row.Selection.Facts["setting.banks"].Text == banks);
            (BankReplaceRouteBinding route, _) = IcMetadataComparisonFixture.ReferenceBaseLocal(publication.RouteId);
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, route.Identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            IcBankReplaceCompileRequest broken = BreakBankAddress(selection, request);

            ArgumentException v2 = Assert.Throws<ArgumentException>(() => V2CompositionPlanCompiler.ValidateAbReference(
                expected.AbLayout, broken.Reference, expected.Definition, route.Local.Map));
            IcFileError ic = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, selection, broken)).Error;

            Assert.Contains("AB address mismatch", v2.Message, StringComparison.Ordinal);
            Assert.Equal(IcFileErrorCode.InvalidCompilation, ic.Code);
            Assert.Equal(v2.Message, ic.Subject);
        }

        /// <summary>Every publication behind the fourteen layouts refuses a corrupted B address before materialization.</summary>
        [Theory]
        [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseLayoutCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
        public void ReferenceBaseMaterializationRejectsBrokenBankAddress(string file, string layoutId, string mapId)
        {
            (IcPublishedRoute publication, IcCatalogSelectionDeclaration declaration, _) =
                IcMetadataComparisonFixture.ReferenceBaseSelections(Comparison.Products.Catalog, file, layoutId)[0];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(Comparison.Products.Catalog,
                publication.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
            (BankReplaceRouteBinding route, _) = IcMetadataComparisonFixture.ReferenceBaseLocal(publication.RouteId);
            (_, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, route.Identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            IcBankReplaceCompileRequest broken = BreakBankAddress(selection, request);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileBankReplace(route.Identity, declaration, broken)).Refusal;

            Assert.Equal(mapId, route.Definition.Layout.MapId);
            IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.StartsWith("AB address mismatch", error.Subject ?? string.Empty, StringComparison.Ordinal);
        }
    }

    private static IcBankReplaceCompileRequest BreakBankAddress(IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        IcBankProcessing b = Assert.Single(selection.Layout.BankProcessing, static bank => bank.Bank == "b-bank");
        IcAddressedRange stored = IcRuleRanges.Resolve(selection.Layout, b.AddressRebases[0].StoredAt);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, stored.Space);
        byte[] bytes = request.Reference.Bytes.ToArray();
        bytes.AsSpan(checked((int)stored.Range.Start), checked((int)stored.Range.Length)).Clear();
        return request with { Reference = new FirmwareArtifactPayload(request.Reference.ArtifactId, bytes) };
    }
}
