// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.FirmwareFamilies;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataEnvelopeProjector
{
    internal static IcFileResult<ImmutableArray<IcProjectedMetadataFamily>> Project(
        IcRuleCatalog catalog, string receiptHash)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(receiptHash);
        ImmutableArray<IcMetadataFamilyEnvelope> declarations =
            [.. catalog.Ics.Values.SelectMany(static ic => ic.MetadataFamilies)];
        try
        {
            EnvelopeResolver resolver = new(declarations, receiptHash, catalog);
            ValidateReadViews(catalog, declarations, resolver);
            return new IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Success(
                [.. declarations.Select(declaration => new IcProjectedMetadataFamily(
                    declaration, resolver.Normalize(declaration)))]);
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure(error.Error);
        }
        catch (FirmwareFamilyNormalizationException error)
        {
            return new IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Failure(
                new IcFileError(IcFileErrorCode.InvalidField, new SourceMark(1, 1),
                    error.Path, error.Message));
        }
    }

    private static void ValidateReadViews(IcRuleCatalog catalog,
        ImmutableArray<IcMetadataFamilyEnvelope> declarations, EnvelopeResolver resolver)
    {
        IcReadView[] views = [.. catalog.Ics.Values.SelectMany(static ic => ic.ReadViews.Values)];
        foreach (IcReadView view in views)
        {
            if (!declarations.Any(owner => owner.MetadataProvider && view.Source is { } source &&
                resolver.Normalize(owner).FamilyId == source.FamilyId && resolver.Normalize(owner).FamilyVersion == source.FamilyVersion &&
                owner.SourceContentHash == source.ContentHash))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact,
                    new SourceMark(1, 1), "metadata-views.provider-ownership", view.Id));
            }
        }
        foreach (IcMetadataFamilyEnvelope owner in declarations.Where(static declaration => declaration.MetadataProvider))
        {
            FirmwareFamilyResolutionDefinition family = resolver.Normalize(owner);
            IcReadView[] selected = [.. views.Where(view => view.Source is { } source &&
                source.FamilyId == family.FamilyId && source.FamilyVersion == family.FamilyVersion &&
                source.ContentHash == owner.SourceContentHash)];
            foreach (FirmwareFullImageMetadataView view in family.FullImageMetadataViews ?? [])
            {
                IcReadView[] matches = [.. selected.Where(candidate => candidate.Id == view.ViewId)];
                string[] members = [.. matches.SelectMany(static candidate => candidate.Members)
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
                if (!members.SequenceEqual(view.MemberIds.Order(StringComparer.Ordinal)) ||
                    matches.Any(candidate => !SameReadView(candidate, view)))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField,
                        owner.Mark, "metadata-views.complete-envelope", view.ViewId));
                }
            }
            if (selected.Any(view => !(family.FullImageMetadataViews ?? []).Any(candidate => candidate.ViewId == view.Id) &&
                !SameDiscriminatorView(view, family, owner.SourceContentHash)))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    owner.Mark, "metadata-views.canonical-view"));
            }
        }
    }

    private static bool SameReadView(IcReadView declaration, FirmwareFullImageMetadataView view)
    {
        return declaration.MapId == view.ImageMap.MapId && declaration.CapacityBytes == view.ImageMap.CapacityBytes &&
            declaration.Access == NvtFwCombiner.Domain.Composition.RegionAccessKind.ReadOnly &&
            declaration.EvidenceRefs.Order(StringComparer.Ordinal).SequenceEqual(view.EvidenceRefs.Order(StringComparer.Ordinal)) &&
            declaration.MetadataBindings.Length == view.MetadataBindings.Count &&
            declaration.MetadataBindings.All(binding => view.MetadataBindings.Any(candidate =>
                binding.Id == candidate.BindingId && binding.StructureId == candidate.Structure.StructureId &&
                binding.Targets.SequenceEqual(candidate.TargetReferences) &&
                binding.EvidenceRefs.Order(StringComparer.Ordinal).SequenceEqual(candidate.EvidenceRefs.Order(StringComparer.Ordinal))));
    }

    // One normalization session owns the graph, memoization and cycle guard.
    // It resolves only explicitly declared provider identities from this tree.
    private sealed class EnvelopeResolver : IFirmwareMetadataStructureDefinitionResolver
    {
        private readonly ImmutableArray<IcMetadataFamilyEnvelope> _declarations;
        private readonly string _receiptHash;
        private readonly Dictionary<IcMetadataFamilyEnvelope, FirmwareFamilyDocument> _documents = [];
        // Confined to this synchronous normalization session.
        private readonly Dictionary<IcMetadataFamilyEnvelope, FirmwareFamilyResolutionDefinition> _families = [];
        private readonly HashSet<IcMetadataFamilyEnvelope> _active = [];

        internal EnvelopeResolver(ImmutableArray<IcMetadataFamilyEnvelope> declarations, string receiptHash, IcRuleCatalog catalog)
        {
            _declarations = declarations;
            _receiptHash = receiptHash;
            HashSet<(string FamilyId, string FamilyVersion)> identities = [];
            foreach (IcMetadataFamilyEnvelope declaration in declarations)
            {
                FirmwareFamilyDocument document = IcMetadataEnvelopeAdmission.ReadFamily(declaration.DocumentJson, declaration.Mark);
                if (!identities.Add((document.FamilyId, document.FamilyVersion)))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.DuplicateId,
                        declaration.Mark, "metadata-families.identity"));
                }
                // The frozen V2 envelope retains its provenance; active Standard metadata follows the retained IC templates.
                if (document.FamilyId == "nt51950-nt51951-dp-perspective")
                {
                    HashSet<string> templates = [.. catalog.Ics.Values.SelectMany(static ic => ic.Layouts.Keys),
                        .. catalog.PublishedRoutes.SelectMany(static route => route.DynamicPublication?.MemoryLayoutRoutes ?? [])
                            .Select(static counterpart => counterpart.MapId)];
                    FirmwareImageMapDocument[] maps = [.. document.ImageMaps.Where(map => templates.Contains(map.MapId))];
                    document = document with
                    {
                        ImageMaps = maps,
                        RegionSets = [.. document.RegionSets.Where(set => maps.Any(map => map.RegionSetIds.Contains(set.RegionSetId)))],
                        FullImageMetadataViews = [.. (document.FullImageMetadataViews ?? []).Where(view => templates.Contains(view.MapId))],
                        FamilyRelationships = [.. (document.FamilyRelationships ?? []).Select(relationship =>
                            relationship is FirmwareSharedFactRelationshipDocument shared ? shared with
                            {
                                Applicability = shared.Applicability with
                                {
                                    MapIds = [.. shared.Applicability.MapIds.Where(templates.Contains)],
                                },
                            } : relationship)],
                    };
                }
                _documents.Add(declaration, document);
            }
        }

        internal FirmwareFamilyResolutionDefinition Normalize(IcMetadataFamilyEnvelope declaration)
        {
            if (_families.TryGetValue(declaration, out FirmwareFamilyResolutionDefinition? family))
            {
                return family;
            }
            if (!_active.Add(declaration))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    declaration.Mark, "metadata-families.provider-cycle"));
            }
            try
            {
                FirmwareFamilyDocument document = _documents[declaration];
                string familyContentHash = document.AbFormatPolicy is null
                    ? _receiptHash : CanonicalSha256.Compute(Encoding.UTF8.GetBytes(declaration.DocumentJson));
                family = FirmwareFamilyResolutionNormalizer.Normalize(document, familyContentHash, this);
                _families.Add(declaration, family);
                return family;
            }
            finally
            {
                _ = _active.Remove(declaration);
            }
        }

        public bool TryResolve(FirmwareMetadataStructureDefinitionReferenceDocument reference,
            out FirmwareMetadataStructureDefinition? definition)
        {
            ArgumentNullException.ThrowIfNull(reference);
            IcMetadataFamilyEnvelope? owner = _declarations.FirstOrDefault(candidate =>
                candidate.MetadataProvider && _documents[candidate].FamilyId == reference.FamilyId &&
                _documents[candidate].FamilyVersion == reference.FamilyVersion &&
                candidate.SourceContentHash == reference.FamilyContentHash);
            FirmwareMetadataStructureDefinition[] matches = owner is null ? [] :
                [.. Normalize(owner).MetadataSets.SelectMany(static set => set.Structures)
                    .Where(structure => structure.Definition.DefinitionId == reference.StructureId)
                    .Select(static structure => structure.Definition)];
            definition = matches.Length > 0 && matches.All(candidate => ReferenceEquals(candidate, matches[0]))
                ? matches[0] : null;
            return definition is not null;
        }
    }
}

internal sealed record IcProjectedMetadataFamily(
    IcMetadataFamilyEnvelope Declaration, FirmwareFamilyResolutionDefinition Family);
