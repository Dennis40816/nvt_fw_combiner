// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static IcFileResult<CompositionPlan> ProjectBankRelocationTrace(IcRuleSelection selection,
        CompositionPlan plan, CompositionPlan parent,
        ImmutableArray<(string BankId, string WorkspaceId)> banks)
    {
        return Capture<CompositionPlan>(selection, () =>
        {
            ImmutableDictionary<string, string>.Builder aliases = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
            foreach ((string bankId, string workspaceId) in banks)
            {
                IcBank bank = selection.Layout.Banks.First(candidate => candidate.Id == bankId);
                IcBankProcessing processing = selection.Layout.BankProcessing.First(candidate => candidate.Bank == bankId);
                foreach (IcAddressRebase rebase in processing.AddressRebases.Where(static item => item.Restore))
                {
                    ByteRange stored = IcRuleRanges.Resolve(selection.Layout, rebase.StoredAt).Range;
                    ByteRange local = new(checked(stored.Start - bank.Start), stored.Length);
                    CompositionOperation[] matches = [.. parent.OrderedOperations.Where(operation =>
                        operation.Kind == CompositionOperationKind.TransformScalar && operation.TargetRange == local &&
                        operation.ScalarTransform!.AddendSource.TargetRegionInstanceId == bank.InstanceId)];
                    if (matches is not [CompositionOperation canonical])
                    {
                        return Missing<CompositionPlan>(selection, "Context.ReferenceBanks.RelocationTrace",
                            "each restored bank address requires one declared parent relocation");
                    }

                    foreach (CompositionOperation operation in plan.OrderedOperations.Where(operation =>
                        operation.Kind == CompositionOperationKind.TransformScalar &&
                        operation.TargetSpaceId == workspaceId && operation.TargetRange == local))
                    {
                        string scope = operation.OperationId[..(operation.OperationId.LastIndexOf('/') + 1)];
                        aliases.Add(operation.OperationId, scope + canonical.OperationId);
                    }
                }
            }

            return new IcFileResult<CompositionPlan>.Success(
                new IcProjectionIdentityMap(aliases.ToImmutable()).TranslateRelocationTrace(plan));
        });
    }
}
