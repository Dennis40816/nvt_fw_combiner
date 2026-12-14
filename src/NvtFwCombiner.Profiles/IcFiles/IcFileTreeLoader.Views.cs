// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static void CheckRuleContracts(IcRule rule)
    {
        if (rule.DefaultContractId is { } id && !rule.Contracts.ContainsKey(id))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, new SourceMark(1, 1), id));
        }
        foreach (IcViewContract contract in rule.Contracts.Values)
        {
            CheckContractIds(contract, new SourceMark(1, 1));
        }
    }

    private static IcLayout BindViewLayout(YamlNode node,
        ImmutableDictionary<string, YamlMapping> definitions, YamlNode document, ImmutableDictionary<string, YamlMapping> documents)
    {
        IcLayout layout = BindLayout(node, definitions);
        if (OptionalText(document, "region-containment") is { } containment)
        {
            layout = layout with { RegionContainment = containment };
        }
        if (OptionalText(node, "physical-map") is { } id)
        {
            YamlNode source = Find(Index(Items(document, "physical-maps")), id, node);
            layout = layout with
            {
                PhysicalRegions = [.. Items(ExpandVersionRegions(Map(source), node, document, documents), "regions")
                    .Select(IcRuleBinder.Region)],
            };
        }
        if (layout.Size.Length is not { } capacity || (layout.PhysicalRegions.IsEmpty && !layout.RegionIssues.IsEmpty))
        {
            return layout;
        }
        try
        {
            return layout with { Geometry = IcContractProjector.CreateGeometry(layout, capacity, layout.Mark) };
        }
        catch (Exception error) when (layout.PhysicalRegions.IsEmpty && error is ArgumentException or IcBindingException)
        {
            // Only a physical map is checked at load. Without one, projection still checks the regions.
            return layout;
        }
        catch (ArgumentException error)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, layout.Mark,
                "physical-map", error.Message));
        }
    }

    private static ImmutableDictionary<string, IcReadView> ReadViews(YamlNode document)
    {
        return Items(document, "read-views").Select(ReadView)
            .ToImmutableDictionary(static view => view.Id, StringComparer.Ordinal);
    }

    // Preserve the admitted metadata diagnostic subjects across the field rename.
    private static IcReadView ReadView(YamlNode node)
    {
        try
        {
            YamlNode source = Required(node, "source");
            long capacity = Hex(Required(node, "capacity"));
            return capacity <= 0
                ? throw Error(node, IcFileErrorCode.InvalidField, "metadata-views.capacity")
                : new IcReadView(Text(node, "id"), Text(node, "map"), RegionAccessKind.ReadOnly,
                [.. FirmwareFullImageMetadataView.SnapshotIds(Strings(node, "members"), "members")],
                Required(node, "metadata") is YamlScalar ? [] :
                    [.. Items(node, "metadata").Select(binding => new IcReadMetadataBinding(Text(binding, "binding-id"),
                        Text(binding, "structure-id"), [.. Items(binding, "target-references").Select(ReadTarget)
                            .OrderBy(static target => target.Kind).ThenBy(static target => target.TargetId, StringComparer.Ordinal)],
                        [.. FirmwareFullImageMetadataView.SnapshotIds(Strings(binding, "evidence-refs"), "evidence-refs")]))
                        .OrderBy(static binding => binding.Id, StringComparer.Ordinal)],
                [.. FirmwareFullImageMetadataView.SnapshotIds(Strings(node, "evidence-refs"), "evidence-refs")])
                {
                    Source = new IcMetadataViewSource(Text(source, "family"), Text(source, "version"), Text(source, "content-hash")),
                    CapacityBytes = capacity,
                };
        }
        catch (ArgumentException error)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, node.Mark, "read-views", error.Message));
        }
    }

    internal static FirmwareMetadataReferenceTarget ReadTarget(YamlNode node)
    {
        try
        {
            return new FirmwareMetadataReferenceTarget(Text(node, "target-kind") switch
            {
                "span" => FirmwareMetadataReferenceTargetKind.Span,
                "field" => FirmwareMetadataReferenceTargetKind.Field,
                "series" => FirmwareMetadataReferenceTargetKind.Series,
                "group" => FirmwareMetadataReferenceTargetKind.Group,
                _ => throw Error(node, IcFileErrorCode.InvalidField, "target-kind"),
            }, Text(node, "target-id"));
        }
        catch (ArgumentException)
        {
            throw Error(node, IcFileErrorCode.InvalidField, "metadata-views.targets");
        }
    }

    private static void CheckViewContracts(IcFacts facts, ImmutableDictionary<string, IcRule> rules)
    {
        foreach (IcLayout layout in facts.Layouts.Values)
        {
            if (layout.ReadViewId is { } view && !facts.ReadViews.ContainsKey(view))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, layout.Mark, view));
            }
        }
        foreach (IcReadView view in facts.ReadViews.Values)
        {
            if (!view.Members.All(facts.IcIds.Contains))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    new SourceMark(1, 1, facts.SourcePath), "metadata-views.members"));
            }
            if (view.MetadataBindings.Select(static binding => binding.StructureId).Distinct(StringComparer.Ordinal).Count() != view.MetadataBindings.Length)
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    new SourceMark(1, 1, facts.SourcePath), "metadata-views.structures"));
            }
            _ = Value(IcFileIdIndex.RequireUnique(view.MetadataBindings.Select(binding => new IdDeclaration("metadata", binding.Id,
                new SourceMark(1, 1, facts.SourcePath)))));
            foreach (IcReadMetadataBinding binding in view.MetadataBindings)
            {
                if (binding.Targets.IsEmpty || binding.Targets.Distinct().Count() != binding.Targets.Length)
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.DuplicateId,
                        new SourceMark(1, 1, facts.SourcePath), binding.Id));
                }
            }
        }
        foreach (IcRuleBinding binding in facts.Bindings.Values)
        {
            IcRule rule = rules[binding.RuleId];
            string? id = binding.ContractId ?? rule.DefaultContractId;
            if (id is null)
            {
                continue;
            }
            if (!rule.Contracts.TryGetValue(id, out IcViewContract? contract))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, binding.Mark, id));
            }
            CheckContractIds(contract, binding.Mark);
            foreach (IcPlanBinding link in binding.Plans)
            {
                IcLayout layout = facts.Layouts[link.LayoutId];
                HashSet<string> regions = layout.PhysicalRegions.IsEmpty
                    ? [.. layout.Regions.Keys] : [.. layout.PhysicalRegions.Select(static region => region.Id)];
                foreach (IcAccessRequirement access in contract.Access)
                {
                    if (string.IsNullOrWhiteSpace(access.Reason) ||
                        (access.Access == RegionAccessKind.Parts && access.AllowedRegions.IsEmpty))
                    {
                        throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, binding.Mark, access.RegionId));
                    }
                    RequireRegion(regions, access.RegionId, binding.Mark);
                    foreach (string child in access.AllowedRegions)
                    {
                        RequireRegion(regions, child, binding.Mark);
                        IcRegion declaration = layout.PhysicalRegions.IsEmpty ? layout.Regions[child] :
                            layout.PhysicalRegions.First(region => region.Id == child);
                        if (access.Access != RegionAccessKind.Parts || declaration.Parent != access.RegionId)
                        {
                            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, binding.Mark, child));
                        }
                    }
                }
                foreach (IcPhysicalView view in contract.Views)
                {
                    if (view.Range is IcEndpoint.Region region)
                    {
                        RequireRegion(regions, region.RegionId, binding.Mark);
                    }
                }
            }
        }
    }

    private static void CheckContractIds(IcViewContract contract, SourceMark mark)
    {
        _ = Value(IcFileIdIndex.RequireUnique(contract.Inputs.Select(input => new IdDeclaration("input", input.SlotId, mark))
            .Concat(contract.Bindings.Select(binding => new IdDeclaration("space", binding.Definition.AddressSpaceId, mark)))
            .Concat(contract.Groups.Select(group => new IdDeclaration("group", group.Definition.GroupId, mark)))
            .Concat(contract.Access.Select(access => new IdDeclaration("access", access.RegionId, mark)))
            .Concat(contract.Views.Select(view => new IdDeclaration("view", view.Id, mark)))));
        HashSet<string> inputs = [.. contract.Inputs.Select(static input => input.SlotId)];
        foreach (string input in contract.Bindings.Select(static binding => binding.Definition.SlotId)
            .Concat(contract.Groups.SelectMany(static group => group.Definition.MemberSlotIds)))
        {
            RequireRegion(inputs, input, mark);
        }
        HashSet<string> boundInputs = [.. contract.Bindings.Select(static binding => binding.Definition.SlotId)];
        foreach (string input in inputs)
        {
            RequireRegion(boundInputs, input, mark);
        }
    }

    private static void RequireRegion(HashSet<string> regions, string id, SourceMark mark)
    {
        if (!regions.Contains(id))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, mark, id));
        }
    }
}
