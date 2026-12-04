// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

// The caller captures bytes once. Neither this request nor its local slices enter a catalog or cache.
internal sealed record IcBankReplaceCompileRequest(
    IcRuleCompileRequest BaseRequest, FirmwareArtifactPayload Reference,
    IcResolvedInput ReferenceBinding, TopologySelection Topology,
    ImmutableArray<IcBankReplaceRequest> Banks);

internal sealed record IcBankReplaceRequest(
    string BankInstanceId, ImmutableArray<ExplicitMapping> Mappings,
    ImmutableArray<IcResolvedInput> TpSources, IcResolvedProcessor Processor)
{
    internal V2RuntimeReferenceReplaceFirmwareVersionEdit? FirmwareVersionEdit { get; init; }
    internal FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? FirmwareVersionMap { get; init; }
}

internal static partial class IcRuleCompiler
{
    internal static IcFileResult<IcCompiledRulePlan> Compile(
        IcRuleCatalog catalog, IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        try
        {
            Compilation sourceContracts = new(catalog, selection, request.BaseRequest);
            sourceContracts.AdmitSourceContracts();
            AdmitBankReplaceRequest(selection, request);
            AdmitBankReplaceSteps(selection);
            Dictionary<string, IcRegion> views = BankReplaceViews(selection, request.Reference);
            AdmitBankViews(selection, views);
            IcExternalInvocation? finalizer = selection.Layout.BankProcessing.Any(static bank =>
                bank.AddressRebases.Any(static rebase => !rebase.Restore))
                ? AdmitPartialBankFinalizerDeclaration(catalog, selection, views["b-bank"].Range.Start) : null;
            List<BankReferencePlanBinding> banks = [];
            ImmutableDictionary<string, ImmutableArray<CompiledValidationRequirement>>.Builder validations =
                ImmutableDictionary.CreateBuilder<string, ImmutableArray<CompiledValidationRequirement>>(StringComparer.Ordinal);
            IcRuleSelection? parent = null;
            foreach (IcBankReplaceRequest bank in request.Banks.OrderBy(static bank => bank.BankInstanceId, StringComparer.Ordinal))
            {
                if (!views.TryGetValue(bank.BankInstanceId, out IcRegion? view))
                {
                    throw BankError(selection, IcFileErrorCode.DanglingReference, bank.BankInstanceId);
                }

                IcRuleSelection local = SelectBankLocal(catalog, selection, bank.BankInstanceId, request.Topology);
                long capacity = local.Layout.Size.Length
                    ?? throw BankError(selection, IcFileErrorCode.MissingFact, "bank-local-prefix-length");
                FirmwareArtifactPayload slice = V2BankReferenceAdmission.CaptureBankReference(
                    request.Reference, view.Range, capacity, $"ab-replace/{bank.BankInstanceId}/reference");
                if (parent is not null && (parent.Binding.Id != local.Binding.Id || parent.Layout.Id != local.Layout.Id || parent.Plan.Id != local.Plan.Id))
                {
                    throw BankError(selection, IcFileErrorCode.InvalidField, "bank-local-parents-differ");
                }

                parent = local;
                IcCompiledRulePlan compiled = Value(Compile(catalog, local,
                    CreateBankLocalRequest(selection, local, request, bank, capacity)));
                ValidateBankReplaceReference(selection, local, request.Reference, request.Topology.ChipCount, views, out _);
                V2BankReferenceAdmission.ValidateLocalBankPlan(compiled.Plan, capacity);
                validations.Add(bank.BankInstanceId, compiled.Validations);
                banks.Add(new BankReferencePlanBinding(bank.BankInstanceId, $"ab-replace/{bank.BankInstanceId}/work",
                    new ByteRange(view.Range.Start, capacity), slice, compiled.Plan));
            }

            CompositionPlan plan = AssembleRuleBankReplace(selection, request, banks, views, finalizer);
            return new IcFileResult<IcCompiledRulePlan>.Success(new IcCompiledRulePlan(plan, selection.Naming)
            {
                BankValidations = validations.ToImmutable(),
                CapturedReferences = [request.Reference, .. banks.Select(static bank => bank.Reference)],
                SourceEnvelope = sourceContracts.Envelope,
            });
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<IcCompiledRulePlan>.Failure(error.Error);
        }
        catch (ArgumentException error)
        {
            return Failure(selection, IcFileErrorCode.InvalidCompilation, error.Message);
        }
        catch (OverflowException)
        {
            return Failure(selection, IcFileErrorCode.RangeOverflow, selection.Plan.Id);
        }
    }

    private static void AdmitBankReplaceRequest(IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        if (request.BaseRequest.FirmwareVersionEdit is not null)
        {
            throw BankError(selection, IcFileErrorCode.InvalidCompilation,
                "profile.v2.runtime-reference-replace.firmware-version-edit-invalid");
        }

        if (selection.Plan.Kind != ExperienceIds.CtrlRamReplace || selection.Plan.Initial.Kind != IcInitialKind.Clone ||
            selection.Plan.Initial.Input != CompositionAddressSpaceIds.ReferenceBase || selection.Layout.BankProcessing.IsEmpty ||
            selection.Layout.Recompute is not null || !selection.Plan.UserMappings.IsEmpty ||
            selection.Plan.Initial.Length != new IcExtent(null, "output", null) ||
            selection.Plan.Initial.Root is not null || selection.Plan.Initial.SizeWithoutSource is not null)
        {
            throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "typed AB Replace only");
        }

        IcResolvedInput[] references = [.. request.BaseRequest.Inputs.Where(static input => input.SlotId == CompositionAddressSpaceIds.ReferenceBase)];
        if (references is not [IcResolvedInput binding] || binding != request.ReferenceBinding ||
            binding.BindingId != request.Reference.ArtifactId || binding.Length != request.Reference.LengthBytes ||
            (binding.Length != selection.Layout.Size.Length &&
             (selection.Layout.SourceEnvelope is null || binding.Length < selection.Layout.Size.Length!.Value)))
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "captured reference-base binding/length");
        }

        if (!request.BaseRequest.Mappings.IsEmpty || request.Banks.Length is < 1 or > 2 ||
            request.Topology.Source != TopologySelectionSource.Requested ||
            !selection.Facts.TryGetValue("ic-count", out IcFactValue? count) ||
            IcRuleSelector.ParseInteger(count) != request.Topology.ChipCount)
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "bank requests/topology");
        }

        string? duplicate = request.Banks.GroupBy(static bank => bank.BankInstanceId, StringComparer.Ordinal)
            .FirstOrDefault(static group => group.Count() > 1)?.Key;
        if (duplicate is not null)
        {
            throw BankError(selection, IcFileErrorCode.DuplicateId, duplicate);
        }

        IcBankReplaceRequest? unknown = request.Banks.FirstOrDefault(static bank => bank.BankInstanceId is not ("a-bank" or "b-bank"));
        if (unknown is not null)
        {
            throw BankError(selection, IcFileErrorCode.DanglingReference, unknown.BankInstanceId);
        }

        AdmitBankReplaceSources(selection, request);

        if (request.BaseRequest.Processors.Keys.Any(key => !selection.Layout.BankProcessing.Any(bank => bank.Finalize == key)))
        {
            throw BankError(selection, IcFileErrorCode.DanglingReference, "unreferenced bank processor resolution");
        }

        string[] expected = selection.Facts.TryGetValue("setting.banks", out IcFactValue? selected) ? selected.Text switch
        {
            "a" => ["a-bank"],
            "b" => ["b-bank"],
            "both" => ["a-bank", "b-bank"],
            _ => throw BankError(selection, IcFileErrorCode.InvalidField, "setting.banks"),
        } : throw BankError(selection, IcFileErrorCode.MissingFact, "setting.banks");
        if (!expected.SequenceEqual(request.Banks.Select(static bank => bank.BankInstanceId).Order(StringComparer.Ordinal)))
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "selected-bank instances");
        }
    }

    private static void AdmitBankReplaceSources(IcRuleSelection selection, IcBankReplaceCompileRequest request)
    {
        // Extend the existing bank request owner; local Compilation retains
        // per-source geometry, envelope and mapping-policy admission.
        IcResolvedInput[]? sharedSources = null;
        foreach (IcBankReplaceRequest bank in request.Banks)
        {
            if (bank.TpSources.IsDefaultOrEmpty)
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "bank-local sources required");
            }

            string? duplicate = bank.TpSources.GroupBy(static source => source.BindingId, StringComparer.Ordinal)
                .FirstOrDefault(static group => group.Count() > 1)?.Key;
            if (duplicate is not null)
            {
                throw BankError(selection, IcFileErrorCode.DuplicateId, duplicate);
            }

            IcResolvedInput[] sources = [.. bank.TpSources.OrderBy(static source => source.BindingId, StringComparer.Ordinal)];
            if (sources.Any(source => source.SlotId != "ctrlram-source" || source.Length is <= 0 or > int.MaxValue ||
                    !request.BaseRequest.Inputs.Contains(source)) ||
                bank.Mappings.IsEmpty || bank.Mappings.Any(mapping => !sources.Any(source => source.BindingId == mapping.SourceBindingId)) ||
                sources.Any(source => !bank.Mappings.Any(mapping => mapping.SourceBindingId == source.BindingId)))
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "bank-local source/mapping bindings");
            }

            if (sharedSources is not null && !sources.SequenceEqual(sharedSources))
            {
                throw BankError(selection, IcFileErrorCode.InvalidField, "selected banks must share source bindings");
            }

            sharedSources = sources;
        }

        IcResolvedInput[] expected = [request.ReferenceBinding, .. request.Banks[0].TpSources];
        if (!request.BaseRequest.Inputs.OrderBy(static input => input.BindingId, StringComparer.Ordinal)
            .SequenceEqual(expected.OrderBy(static input => input.BindingId, StringComparer.Ordinal)))
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "reference plus exact source bindings required");
        }
    }

    private static Dictionary<string, IcRegion> BankReplaceViews(IcRuleSelection selection, FirmwareArtifactPayload reference)
    {
        Dictionary<string, IcRegion> views = new(StringComparer.Ordinal);
        foreach (IcBank bank in selection.Layout.Banks)
        {
            if (!views.TryAdd(bank.Id, selection.Layout.Regions.TryGetValue(bank.Id, out IcRegion? region) ? region
                : throw BankError(selection, IcFileErrorCode.DanglingReference, bank.Id)))
            {
                throw BankError(selection, IcFileErrorCode.DuplicateId, bank.Id);
            }

            if (region.Origin != "map" || region.Parent is null || region.Range.Start != bank.Start ||
                region.Range.EndExclusive > reference.LengthBytes)
            {
                throw BankError(selection, IcFileErrorCode.RegionOutsideLayout, bank.Id);
            }
        }

        return views.Count != 2 || !views.TryGetValue("a-bank", out IcRegion? a) || !views.TryGetValue("b-bank", out IcRegion? b) ||
            a.Range.Start != 0 || b.Range.Start != a.Range.Length || b.Range.Length != a.Range.Length ||
            b.Range.EndExclusive != selection.Layout.Size.Length
            ? throw BankError(selection, IcFileErrorCode.InvalidField, "contiguous equal-sized AB bank facets")
            : views;
    }

    internal static IcRuleSelection SelectBankLocal(
        IcRuleCatalog catalog, IcRuleSelection selection, string bankId, TopologySelection topology)
    {
        IcBankProcessing[] links = [.. selection.Layout.BankProcessing.Where(item => item.Bank == bankId)];
        if (links is not [IcBankProcessing link] || !selection.Ic.Bindings.TryGetValue(link.RuleId, out IcRuleBinding? binding))
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "unique bank-local rule: " + bankId);
        }

        if (selection.Binding.IcRefs is not [string member] || !binding.IcRefs.Contains(member, StringComparer.Ordinal))
        {
            throw BankError(selection, IcFileErrorCode.InvalidField, "same-IC bank-local parent");
        }

        if (!catalog.Rules.TryGetValue(binding.RuleId, out IcRule? rule) ||
            !rule.IcRefs.Contains(member, StringComparer.Ordinal) || binding.Plans.IsEmpty || binding.Variants.IsEmpty ||
            binding.Plans.Any(link => !selection.Ic.Layouts.ContainsKey(link.LayoutId) ||
                !rule.Plans.ContainsKey(link.PlanId) || !rule.Naming.ContainsKey(link.NamingId)))
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "bank-local rule/plan/layout/naming declaration");
        }

        if (binding.Variants.Length != 1 || binding.Plans.GroupBy(static link => link.LayoutId, StringComparer.Ordinal)
            .Any(static group => group.Count() != 1))
        {
            throw BankError(selection, IcFileErrorCode.AmbiguousVariant, "bank-local rule binding");
        }

        long[] lengths = [.. binding.Plans.Select(item => selection.Ic.Layouts[item.LayoutId].Size.Length)
            .OfType<long>().Distinct()];
        if (lengths is not [long length])
        {
            throw BankError(selection, IcFileErrorCode.MissingFact, "unique bank-local prefix length");
        }

        IcRuleSelection local = Value(IcRuleSelector.Select(catalog, member, link.RuleId, selection.Facts
            .SetItem("reference-base.length", IcFactValue.Integer(length))
            .SetItem("ic-count", IcFactValue.Integer(topology.ChipCount))));
        return local.Ic != selection.Ic || local.Plan.Kind != ExperienceIds.CtrlRamReplace ||
            !local.Layout.Banks.IsEmpty || !local.Layout.BankProcessing.IsEmpty || local.Layout.Recompute is not null ||
            local.Plan.Initial.Kind != IcInitialKind.Clone || local.Plan.Initial.Input != CompositionAddressSpaceIds.ReferenceBase
            ? throw BankError(selection, IcFileErrorCode.UnsupportedPlan, "bank-local Replace parent")
            : local;
    }

    internal static IcRuleCompileRequest CreateBankLocalRequest(IcRuleSelection outer,
        IcRuleSelection local, IcBankReplaceCompileRequest request, IcBankReplaceRequest bank, long capacity)
    {
        IcStep[] steps = [.. local.Plan.Pre, .. local.Plan.Steps, .. local.Plan.Post];
        IcStep[] processors = [.. steps.Where(step => step.Kind == IcStepKind.Integrity &&
            IcRuleSelector.Matches(step.When, local.Facts, step.Mark))];
        return processors is not [IcStep { Run: { } run }] ||
            bank.Mappings.Any(mapping => mapping.TargetSpaceId != CompositionAddressSpaceIds.OutputImage ||
                mapping.TargetRange.EndExclusive > capacity)
            ? throw BankError(outer, IcFileErrorCode.InvalidField, "bank-local source/mapping boundary")
            : new IcRuleCompileRequest(
                [request.ReferenceBinding with { Length = capacity }, .. bank.TpSources], bank.Mappings,
                ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run, bank.Processor))
            {
                FirmwareVersionEdit = bank.FirmwareVersionEdit,
                FirmwareVersionMap = bank.FirmwareVersionMap,
            };
    }
}
