// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank selection and partial native count refusals with the V2 source.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>Empty, duplicated and oversized bank lists retain the V2 boundary issue.</summary>
        [Theory]
        [InlineData("NT51929", 0)]
        [InlineData("NT51929", 1)]
        [InlineData("NT51929", 2)]
        [InlineData("NT51950", 0)]
        [InlineData("NT51950", 1)]
        [InlineData("NT51950", 2)]
        public void BankSelectionShapeRetainsV2Refusal(string icId, int counterexample)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection(icId, "1-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            V2RuntimeReferenceBankReplaceRequest first = BankSelectionSourceRequests(prepared, request)[0];
            V2RuntimeReferenceBankReplaceRequest[] changed = counterexample switch
            {
                0 => [],
                1 => [first, first],
                2 => [first, first, first],
                _ => throw new ArgumentOutOfRangeException(nameof(counterexample)),
            };
            BuiltInAbCtrlRamRoute v2 = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();
            BuiltInAbCtrlRamRoute ic = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

            ArgumentException expected = Assert.Throws<ArgumentException>(() => v2.Compile(changed));
            BuiltInFirmwareSourceResult<CompiledComposition> actual = ic.Compile(changed);

            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            CompositionIssue[] issues = [new CompositionIssue("input.bank-reference.invalid", expected.Message, CompositionSlotIds.ReplaceBase)];
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, actual.GetIssues(), "selection.issues"));
        }

        /// <summary>A decoded partial count outside the supported range keeps the V2 read diagnostic at both source entries.</summary>
        [Theory]
        [InlineData("NT51950", 0)]
        [InlineData("NT51950", 3)]
        [InlineData("NT51951", 0)]
        [InlineData("NT51951", 3)]
        public void PartialBankInvalidNativeCountRetainsV2Refusal(string icId, byte count)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (CapabilityRouteIdentity identity, IcRuleSelection selection) = Comparison.BankProofSelection(icId, "1-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            BuiltInAbCtrlRamRoute ic = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();
            byte[] bytes = [.. request.Reference.Bytes];
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(bytes.AsSpan(0, checked((int)ic.LocalBankRange.Length)),
                ic.Layout.V2Details.Provenance.PhysicalContext.NvtEndFlagResolution, out FirmwareConfigMetadata metadata, out _));
            bytes[checked((int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = count;
            FirmwareArtifactPayload reference = new(request.Reference.ArtifactId, bytes);
            V2BuiltInFirmwareSource v2 = new();

            BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> expectedRoute = v2.ReadAbCtrlRamRoute(identity, reference);
            BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> actualRoute = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, reference);
            AbReferenceValidation expectedValidation = v2.ValidateAbReference(prepared.AbLayout, bytes);
            AbReferenceValidation actualValidation = Comparison.Products.DynamicSource.ValidateAbReference(ic.Layout, bytes);

            _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(expectedRoute);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(actualRoute);
            Assert.NotEmpty(expectedRoute.GetIssues());
            Assert.NotEmpty(expectedValidation.Issues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedRoute.GetIssues(), actualRoute.GetIssues(), "route.issues"));
            Assert.Null(IcContractStructuralComparer.FirstDifference(expectedValidation, actualValidation, "validation"));
        }
    }
}
