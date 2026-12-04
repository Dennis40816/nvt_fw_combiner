// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank version map preparation refusals at the public source callback.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>An aliased Reference with a legal bank edit retains V2's complete AB refusal.</summary>
        [Fact]
        public void BankVersionAliasedReferencePreparationRefusalMatchesV2()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection _) = Comparison.BankProofSelection("NT51929", "1-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest seed, IcRuleSelection _) =
                Comparison.PrepareBankFirmwareVersionComparison(identity.RouteId, 1, "a", "a-bank");
            IcBankReplaceCompileRequest request = seed with
            {
                Reference = new FirmwareArtifactPayload("other-reference", seed.Reference.Bytes),
                ReferenceBinding = seed.ReferenceBinding with { BindingId = "other-reference" },
            };
            V2RuntimeReferenceBankReplaceRequest[] banks = BankSelectionSourceRequests(prepared, request);
            BuiltInAbCtrlRamRoute v2 = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();
            BuiltInAbCtrlRamRoute ic = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

            ArgumentException expected = Assert.Throws<ArgumentException>(() => v2.Compile(banks));
            BuiltInFirmwareSourceResult<CompiledComposition> actual = ic.Compile(banks);

            _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
            CompositionIssue[] issues = [new CompositionIssue("input.bank-reference.invalid", expected.Message, CompositionSlotIds.ReplaceBase)];
            Assert.Empty(IcContractStructuralComparer.AllDifferences(issues, actual.GetIssues(), "Public.Issues"));
        }
    }
}
