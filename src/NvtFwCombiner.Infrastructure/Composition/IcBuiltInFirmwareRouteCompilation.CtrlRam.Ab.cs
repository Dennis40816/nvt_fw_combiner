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
        try
        {
            V2BankReferenceAdmission.ValidateSelectedBankCount(requests.Count);
            string banks = requests.Count == 2 ? "both" : requests[0].BankInstanceId == "a-bank" ? "a" : "b";
            BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
                ImmutableDictionary<string, IcFactValue> Facts)> candidate = SelectBankReplaceCandidate(
                    identity, row, count, banks, requests);
            if (candidate is BuiltInFirmwareSourceResult<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
                ImmutableDictionary<string, IcFactValue> Facts)>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
            }
            (IcCatalogSelectionDeclaration declaration, IcRuleSelection outer, ImmutableDictionary<string, IcFactValue> facts) = candidate.Require();
            TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(count);
            ImmutableArray<IcBankReplaceRequest>.Builder localRequests = ImmutableArray.CreateBuilder<IcBankReplaceRequest>();
            ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers = ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
            IcResolvedInput referenceBinding = new(reference.ArtifactId, CompositionAddressSpaceIds.ReferenceBase, reference.LengthBytes);
            V2ExplicitMappingInputBinding[]? sharedSources = null;
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (V2RuntimeReferenceBankReplaceRequest bank in requests.OrderBy(static bank => bank.BankInstanceId, StringComparer.Ordinal))
            {
                V2BankReferenceAdmission.ValidateSelectedBank(bank.BankInstanceId, seen);
                IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_source.Catalog.Require(), outer, bank.BankInstanceId, topology);
                V2CompositionPlanCompiler.ValidateRuntimeReferenceBankBinding(bank.Replace, reference.ArtifactId,
                    local.Layout.Size.Length!.Value, outer.Layout.BankProcessing.Any(static processing =>
                        processing.AddressRebases.Any(static rebase => !rebase.Restore))
                        ? "Bank-local Reference binding must identify the captured AB Reference and its local prefix."
                        : "Bank-local Reference binding must identify the captured AB Reference and local capacity.");
                sharedSources = V2BankReferenceAdmission.RequireSharedBankSources(bank, sharedSources);
                IReadOnlyList<CompositionIssue> admissionIssues = IcContractProjector.ValidateRuntimeReferenceRequest(local, bank.Replace);
                if (admissionIssues.Count != 0)
                {
                    throw LocalBankRefusal(admissionIssues);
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
                IcBankReplaceRequest localRequest = new(bank.BankInstanceId, [.. bank.Replace.Mappings],
                    [.. bank.Replace.Bindings.Where(static input => input.SlotId == "ctrlram-source")
                        .Select(static input => new IcResolvedInput(input.BindingId, input.SlotId, input.ExactLengthBytes))], processor)
                {
                    FirmwareVersionEdit = bank.Replace.FirmwareVersionEdit,
                };
                BuiltInFirmwareSourceResult<IcBankReplaceRequest> staged = CompileCtrlRamBank(identity, outer, local,
                    new IcBankReplaceCompileRequest(new IcRuleCompileRequest([referenceBinding, .. localRequest.TpSources], [], []),
                        reference, referenceBinding, topology, [localRequest]));
                if (staged is BuiltInFirmwareSourceResult<IcBankReplaceRequest>.Refused bankRefused)
                {
                    return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(bankRefused.Refusal);
                }
                localRequests.Add(staged.Require());
                foreach (string run in outer.Layout.BankProcessing.Where(item => item.Bank == bank.BankInstanceId)
                    .Select(static item => item.Finalize).OfType<string>())
                {
                    finalizers[run] = ResolveManifestProcessor(_source.Catalog.Require(), run, outer);
                }
            }
            IcBankReplaceCompileRequest request = new(new IcRuleCompileRequest(
                [referenceBinding, .. localRequests[0].TpSources], [], finalizers.ToImmutable()),
                reference, referenceBinding, topology, localRequests.ToImmutable());
            return CompileSelectedBanks(identity, row, declaration, outer, request, layout, facts);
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

    private BuiltInFirmwareSourceResult<IcBankReplaceRequest> CompileCtrlRamBank(CapabilityRouteIdentity identity,
        IcRuleSelection outer, IcRuleSelection local, IcBankReplaceCompileRequest request)
    {
        BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest> resolved = ResolveBankFirmwareVersionMaps(identity, outer, request);
        if (resolved is BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest>.Refused refused)
        {
            return refused.Refusal.CompilationIssues.IsEmpty
                ? new BuiltInFirmwareSourceResult<IcBankReplaceRequest>.Refused(refused.Refusal)
                : throw LocalBankRefusal(refused.Refusal.CompilationIssues);
        }
        request = resolved.Require();
        IcBankReplaceRequest bank = request.Banks[0];
        // Complete the existing local compiler before admitting the next bank, as V2 does.
        IcFileResult<IcCompiledRulePlan> compiled = IcRuleCompiler.Compile(_source.Catalog.Require(), local,
            IcRuleCompiler.CreateBankLocalRequest(outer, local, request, bank, local.Layout.Size.Length!.Value));
        return compiled is not IcFileResult<IcCompiledRulePlan>.Failure failure
            ? new BuiltInFirmwareSourceResult<IcBankReplaceRequest>.Available(bank)
            : failure.Error.CompilationIssues.IsEmpty
                ? DynamicFailure<IcBankReplaceRequest>(failure.Error)
                : throw LocalBankRefusal(failure.Error.CompilationIssues);
    }

    // As in V2, a refused bank-local request leaves the bank loop as one message that the AB boundary reports on the Reference.
    private static ArgumentException LocalBankRefusal(IReadOnlyList<CompositionIssue> issues)
    {
        return new ArgumentException(string.Join("; ", issues.Select(static issue => issue.Message)));
    }
}
