// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class IcRuleRouteComparisonTests
{
    public sealed partial class Group04
    {
        /// <summary>A single-bank image cannot supply the B bank for a firmware version edit.</summary>
        [Fact]
        public void BankVersionEditReportsShortReferenceAtMapResolution()
        {
            (CapabilityRouteIdentity identity, IcRuleSelection rule) = Comparison.BankProofSelection("NT51929", "1-ic");
            (_, IcBankReplaceCompileRequest request, _) = Comparison.PrepareBankFirmwareVersionComparison(
                identity.RouteId, 1, "both", "b-bank");
            int bankLength = checked((int)rule.Layout.Regions["a-bank"].Range.Length);
            FirmwareArtifactPayload reference = new(request.Reference.ArtifactId, request.Reference.Bytes[..bankLength]);

            BuiltInFirmwareSourceResult<CompiledComposition> result = Comparison.Products.DynamicSource.Compilation.CompileBankReplace(
                identity, Comparison.DynamicDeclaration(identity, rule), request with { Reference = reference });

            BuiltInFirmwareSourceRefusal refusal =
                Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(result).Refusal;
            IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
            Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
            Assert.Equal("Bank or local prefix exceeds the captured Reference. (Parameter 'bankRange')", error.Subject);
            CompositionIssue issue = Assert.Single(result.GetIssues());
            Assert.Equal("capability.route.unavailable", issue.Code);
            Assert.Equal("CompilationRejected: Bank or local prefix exceeds the captured Reference. (Parameter 'bankRange')",
                issue.Message);
        }

        /// <summary>A short CtrlRAM source retains the bank-local explanation on the public Reference issue.</summary>
        [Fact]
        public void BankReplaceReportsShortCtrlRamSourceOnReference()
        {
            (CapabilityRouteIdentity identity, _) = Comparison.BankProofSelection("NT51929", "1-ic");
            (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, _) =
                Comparison.PrepareBankFirmwareVersionComparison(identity.RouteId, 1, "a", "a-bank");
            IcBankReplaceRequest bank = Assert.Single(request.Banks);
            IcResolvedInput source = Assert.Single(bank.TpSources);
            IcBankReplaceCompileRequest shortInput = request with
            {
                Banks = [bank with { TpSources = [source with { Length = 1 }] }],
            };
            BuiltInAbCtrlRamRoute route = Comparison.Products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();

            BuiltInFirmwareSourceResult<CompiledComposition> result = route.Compile(BankSelectionSourceRequests(prepared, shortInput));

            CompositionIssue issue = Assert.Single(result.GetIssues());
            Assert.Equal("input.bank-reference.invalid", issue.Code);
            Assert.Equal("Runtime reference-replace mapping source range escapes its concrete immutable binding.", issue.Message);
            Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        }
    }
}
