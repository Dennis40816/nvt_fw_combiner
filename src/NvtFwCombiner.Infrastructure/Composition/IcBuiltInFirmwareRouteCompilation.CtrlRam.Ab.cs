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
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileCtrlRamBanks(CapabilityRouteIdentity identity,
        IcPublishedRoute row, FirmwareArtifactPayload reference, int count,
        IReadOnlyList<V2RuntimeReferenceBankReplaceRequest> requests, CompiledComposition layout)
    {
        try
        {
            return IcDocument.Bind(() => CompileRequestedBanks(identity, row, reference, count, requests, layout),
                DynamicFailure<CompiledComposition>);
        }
        catch (ArgumentException exception)
        {
            return DynamicFailure<CompiledComposition>(new CompositionIssue(CompositionIssueCodes.BankReferenceInvalid,
                exception.Message, CompositionSlotIds.ReplaceBase));
        }
    }

    private BuiltInFirmwareSourceResult<CompiledComposition> CompileRequestedBanks(CapabilityRouteIdentity identity,
        IcPublishedRoute row, FirmwareArtifactPayload reference, int count,
        IReadOnlyList<V2RuntimeReferenceBankReplaceRequest> requests, CompiledComposition layout)
    {
        BankReferenceAdmission.ValidateSelectedBankCount(requests.Count);
        string banks = requests.Count == 2 ? "both" : requests[0].BankInstanceId == "a-bank" ? "a" : "b";
        BuiltInFirmwareSourceResult<IcBankReplaceCandidate> candidate = SelectBankReplaceCandidate(
            identity, row, count, banks, requests);
        if (candidate is BuiltInFirmwareSourceResult<IcBankReplaceCandidate>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        (IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleSelection outer,
            ImmutableDictionary<string, IcFactValue> facts) = candidate.Require();
        TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(count);
        ImmutableArray<IcBankReplaceRequest>.Builder localRequests = ImmutableArray.CreateBuilder<IcBankReplaceRequest>();
        ImmutableDictionary<string, IcResolvedProcessor>.Builder finalizers = ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        IcResolvedInput referenceBinding = new(reference.ArtifactId, CompositionAddressSpaceIds.ReferenceBase, reference.LengthBytes);
        V2ExplicitMappingInputBinding[]? sharedSources = null;
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (V2RuntimeReferenceBankReplaceRequest bank in requests.OrderBy(static bank => bank.BankInstanceId, StringComparer.Ordinal))
        {
            BankReferenceAdmission.ValidateSelectedBank(bank.BankInstanceId, seen);
            IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_source.Catalog.Require(), outer, bank.BankInstanceId, topology);
            BankReferenceAdmission.ValidateRuntimeReferenceBankBinding(bank.Replace, reference.ArtifactId,
                local.Layout.Size.Length!.Value, outer.Layout.BankFinalization == BankReferenceFinalizationKind.RunAbHeaderProcessor
                    ? "Bank-local Reference binding must identify the captured AB Reference and its local prefix."
                    : "Bank-local Reference binding must identify the captured AB Reference and local capacity.");
            sharedSources = BankReferenceAdmission.RequireSharedBankSources(bank, sharedSources);
            IcFileResult<IcRuntimeReferenceInputs> admission = IcRuntimeReferenceInputs.Admit(local, bank.Replace);
            if (admission is IcFileResult<IcRuntimeReferenceInputs>.Failure failure)
            {
                return LocalBankRefusal<CompiledComposition>(failure.Error.CompilationIssues);
            }
            IcRuntimeReferenceInputs inputs = IcDocument.Value(admission);
            BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>> processors =
                ResolveCtrlRamProcessors(local, inputs.Request);
            if (processors is BuiltInFirmwareSourceResult<ImmutableDictionary<string, IcResolvedProcessor>>.Refused processorRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(processorRefused.Refusal);
            }
            IcResolvedProcessor[] active = [.. processors.Require().Values];
            if (active is not [IcResolvedProcessor processor])
            {
                return _source.Missing<CompiledComposition>("Dynamic.ReferenceBanks.LocalProcessor");
            }
            IcBankReplaceRequest localRequest = new(bank.BankInstanceId, inputs.Mappings,
                [.. inputs.Inputs.Where(static input => input.SlotId == "ctrlram-source")], processor)
            {
                PreparedReference = inputs,
                FirmwareVersionEdit = inputs.Request.FirmwareVersionEdit,
                FirmwareVersionEditEnabled = _source.Publication.Features.IsEnabled(identity.IcId, FeatureScope.Plan, "NfcFirmwareVersionEdit"),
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
        return CompileSelectedBanks(identity, route, declaration, outer, request, layout, facts);
    }

    private BuiltInFirmwareSourceResult<IcBankReplaceRequest> CompileCtrlRamBank(CapabilityRouteIdentity identity,
        IcRuleSelection outer, IcRuleSelection local, IcBankReplaceCompileRequest request)
    {
        BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest> resolved = IcDocument.Bind(
            () => ResolveBankFirmwareVersionMaps(identity, outer, request, local), DynamicFailure<IcBankReplaceCompileRequest>);
        if (resolved is BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest>.Refused refused)
        {
            return refused.Refusal.CompilationIssues.IsEmpty
                ? new BuiltInFirmwareSourceResult<IcBankReplaceRequest>.Refused(refused.Refusal)
                : LocalBankRefusal<IcBankReplaceRequest>(refused.Refusal.CompilationIssues);
        }
        request = resolved.Require();
        IcBankReplaceRequest bank = request.Banks[0];
        // Complete the existing local compiler before admitting the next bank, as V2 does.
        IcFileResult<IcCompiledBankLocal> compiled = IcRuleCompiler.CompileBankLocal(_source.Catalog.Require(),
            outer, local, request, bank, local.Layout.Size.Length!.Value);
        return compiled is not IcFileResult<IcCompiledBankLocal>.Failure failure
            ? new BuiltInFirmwareSourceResult<IcBankReplaceRequest>.Available(bank with { PreparedLocal = IcDocument.Value(compiled) })
            : failure.Error.CompilationIssues.IsEmpty
                ? DynamicFailure<IcBankReplaceRequest>(failure.Error)
                : LocalBankRefusal<IcBankReplaceRequest>(failure.Error.CompilationIssues);
    }

    private static BuiltInFirmwareSourceResult<T>.Refused LocalBankRefusal<T>(IReadOnlyList<CompositionIssue> issues)
    {
        return DynamicFailure<T>(new CompositionIssue(CompositionIssueCodes.BankReferenceInvalid,
            string.Join("; ", issues.Select(static issue => issue.Message)), CompositionSlotIds.ReplaceBase));
    }
}
