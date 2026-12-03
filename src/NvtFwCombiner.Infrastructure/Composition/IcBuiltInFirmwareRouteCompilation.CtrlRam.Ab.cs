// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileCtrlRamBanks(CapabilityRouteIdentity identity,
        IcPublishedRoute row, FirmwareArtifactPayload reference, int count,
        IReadOnlyList<V2RuntimeReferenceBankReplaceRequest> requests, CompiledComposition layout)
    {
        string banks = requests.Count == 2 ? "both" : requests[0].BankInstanceId == "a-bank" ? "a" : "b";
        IcCatalogSelectionDeclaration[] matches = [.. row.Publication.Selections.Where(declaration =>
            declaration.Facts.TryGetValue("ic-count", out IcFactValue? fact) && IcRuleSelector.ParseInteger(fact) == count &&
            declaration.Facts.TryGetValue("setting.banks", out IcFactValue? selected) && selected.Text == banks)];
        if (matches is not [IcCatalogSelectionDeclaration declaration])
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceBanks.ExactCountAndBankSelection");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> selectedRule = SelectDynamicDeclaration(identity, declaration, declaration.Facts);
        if (selectedRule is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        try
        {
            IcRuleSelection outer = selectedRule.Require();
            TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(count);
            ImmutableArray<IcBankReplaceRequest>.Builder localRequests = ImmutableArray.CreateBuilder<IcBankReplaceRequest>();
            ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers = ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
            foreach (V2RuntimeReferenceBankReplaceRequest bank in requests)
            {
                if (bank.Replace.FirmwareVersionEdit is not null)
                {
                    return _source.Missing<CompiledComposition>("Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration");
                }
                IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_source.Catalog.Require(), outer, bank.BankInstanceId, topology);
                BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>> processors =
                    ResolveCtrlRamProcessors(local, bank.Replace);
                if (processors is BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>>.Refused processorRefused)
                {
                    return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(processorRefused.Refusal);
                }
                IcResolvedProcessor[] active = [.. processors.Require().Values];
                if (active is not [IcResolvedProcessor processor])
                {
                    return _source.Missing<CompiledComposition>("Dynamic.ReferenceBanks.LocalProcessor");
                }
                localRequests.Add(new(bank.BankInstanceId, [.. bank.Replace.Mappings],
                    [.. bank.Replace.Bindings.Where(static input => input.SlotId == "ctrlram-source")
                        .Select(static input => new IcResolvedInput(input.BindingId, input.SlotId, input.ExactLengthBytes))], processor));
                foreach (string run in outer.Layout.BankProcessing.Where(item => item.Bank == bank.BankInstanceId)
                    .Select(static item => item.Finalize).OfType<string>())
                {
                    finalizers[run] = ResolveManifestProcessor(_source.Catalog.Require(), run, outer);
                }
            }
            IcResolvedInput referenceBinding = new(reference.ArtifactId, CompositionAddressSpaceIds.ReferenceBase, reference.LengthBytes);
            IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest(
                [referenceBinding, .. localRequests[0].TpSources], [], finalizers.ToImmutable()),
                reference, referenceBinding, topology, localRequests.ToImmutable());
            return CompileBankReplace(identity, declaration, request, layout);
        }
        catch (IcBindingException exception)
        {
            return DynamicFailure<CompiledComposition>(exception.Error);
        }
    }
}
