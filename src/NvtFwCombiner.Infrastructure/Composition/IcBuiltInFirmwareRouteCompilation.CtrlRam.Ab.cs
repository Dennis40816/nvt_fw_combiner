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
        BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
            ImmutableDictionary<string, IcFactValue> Facts)> candidate = SelectBankReplaceCandidate(
                identity, row, count, banks, requests);
        if (candidate is BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
            ImmutableDictionary<string, IcFactValue> Facts)>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        try
        {
            (IcCatalogSelectionDeclaration declaration, IcRuleSelection outer, ImmutableDictionary<string, IcFactValue> facts) = candidate.Require();
            TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(count);
            ImmutableArray<IcBankReplaceRequest>.Builder localRequests = ImmutableArray.CreateBuilder<IcBankReplaceRequest>();
            ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers = ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
            foreach (V2RuntimeReferenceBankReplaceRequest bank in requests)
            {
                IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_source.Catalog.Require(), outer, bank.BankInstanceId, topology);
                V2CompositionPlanCompiler.ValidateRuntimeReferenceBankBinding(bank.Replace, reference.ArtifactId,
                    local.Layout.Size.Length!.Value, outer.Layout.BankProcessing.Any(static processing =>
                        processing.AddressRebases.Any(static rebase => !rebase.Restore))
                        ? "Bank-local Reference binding must identify the captured AB Reference and its local prefix."
                        : "Bank-local Reference binding must identify the captured AB Reference and local capacity.");
                IReadOnlyList<CompositionIssue> bindingIssues = ValidateRuntimeReferenceBindings(local, bank.Replace);
                if (bindingIssues.Count != 0)
                {
                    return DynamicFailure<CompiledComposition>(new CompositionIssue("input.bank-reference.invalid",
                        string.Join("; ", bindingIssues.Select(static issue => issue.Message)), CompositionSlotIds.ReplaceBase));
                }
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
                        .Select(static input => new IcResolvedInput(input.BindingId, input.SlotId, input.ExactLengthBytes))], processor)
                {
                    FirmwareVersionEdit = bank.Replace.FirmwareVersionEdit,
                });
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
            return CompileBankReplace(identity, declaration, request, layout, facts);
        }
        catch (IcBindingException exception)
        {
            return DynamicFailure<CompiledComposition>(exception.Error);
        }
        catch (ArgumentException exception)
        {
            return DynamicFailure<CompiledComposition>(new CompositionIssue("input.bank-reference.invalid",
                exception.Message, CompositionSlotIds.ReplaceBase));
        }
    }
}
