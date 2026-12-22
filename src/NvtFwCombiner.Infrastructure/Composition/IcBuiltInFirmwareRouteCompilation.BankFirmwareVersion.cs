// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest> ResolveBankFirmwareVersionMaps(
        CapabilityRouteIdentity identity, IcRuleSelection outer, IcBankReplaceCompileRequest request, IcRuleSelection? selectedLocal)
    {
        try
        {
            TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(request.Topology.ChipCount);
            ImmutableArray<IcBankReplaceRequest>.Builder banks = ImmutableArray.CreateBuilder<IcBankReplaceRequest>();
            foreach (IcBankReplaceRequest bank in request.Banks)
            {
                if (bank.FirmwareVersionEdit is null)
                {
                    banks.Add(bank);
                    continue;
                }

                IcRuleSelection local = selectedLocal ?? IcRuleCompiler.SelectBankLocal(_source.Catalog.Require(), outer, bank.BankInstanceId, topology);
                IcPublishedRoute[] parents = _source.Publication.FindDynamicBankLocals(identity, local);
                if (parents is not [IcPublishedRoute parent])
                {
                    return _source.Missing<IcBankReplaceCompileRequest>("Dynamic.ReferenceBanks.DeclaredLocalAssociation");
                }

                FirmwareArtifactPayload slice = BankReferenceAdmission.CaptureBankReference(request.Reference,
                    outer.Layout.Regions[bank.BankInstanceId].Range, local.Layout.Size.Length!.Value, request.ReferenceBinding.BindingId);
                CapabilityRouteIdentity localIdentity = new(identity.IcId, ExperienceIds.CtrlRamReplace,
                    parent.Publication.Axes.IcCountVariant, parent.Publication.Axes.MapVariant);
                BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> facts =
                    ReadDynamicPhysicalFacts(localIdentity, local, [slice], topology, out FirmwareMapResolutionResult? mapResolution);
                if (facts is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused refused)
                {
                    return mapResolution is null
                        ? new BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest>.Refused(refused.Refusal)
                        : DynamicFailure<IcBankReplaceCompileRequest>(MapResolutionAdmission.PreparationFailureIssues(refused.Refusal.CompilationIssues));
                }
                banks.Add(bank with { FirmwareVersionMap = facts.Require() });
            }

            return new BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest>.Available(request with { Banks = banks.ToImmutable() });
        }
        catch (IcBindingException exception)
        {
            return DynamicFailure<IcBankReplaceCompileRequest>(exception.Error);
        }
        catch (ArgumentException exception)
        {
            return DynamicFailure<IcBankReplaceCompileRequest>(new IcFileError(IcFileErrorCode.InvalidCompilation, outer.Plan.Mark, exception.Message));
        }
        catch (OverflowException)
        {
            return DynamicFailure<IcBankReplaceCompileRequest>(new IcFileError(IcFileErrorCode.RangeOverflow, outer.Plan.Mark, outer.Plan.Id));
        }
    }
}
