using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Metadata;

/// <summary>Derived DP Version and Jira facts from one successfully decoded DPCMI structure.</summary>
public sealed record DpcmiMetadataFacts(
    byte MajorVersion,
    byte MinorVersion,
    ushort JiraNumber,
    ByteRange ResolvedRange)
{
    /// <summary>Four uppercase hexadecimal digits used by output naming.</summary>
    public string VersionToken =>
        FormattableString.Invariant($"{MajorVersion:X2}{MinorVersion:X2}");

    /// <summary>Technical Jira badge, absent only when the declared value is zero.</summary>
    public string? JiraBadge =>
        JiraNumber == 0 ? null : $"AUTO_PRJ-{JiraNumber}";
}

/// <summary>Projects DPCMI raw fields into their accepted derived semantic facts.</summary>
public static class DpcmiMetadataProjector
{
    /// <summary>Selects the declared version carriers through the existing DPCMI field contract.</summary>
    internal static IReadOnlyList<FirmwareMetadataField> GetVersionFields(MetadataPlanEntry entry)
    {
        return entry.StructureDefinition.Definition.DefinitionId != DpcmiMetadataContract.StructureId ||
            !entry.Purposes.Contains(MetadataReferencePurpose.Version)
            ? []
            : Array.AsReadOnly(entry.StructureDefinition.Fields.Where(field =>
                (field.FieldId == DpcmiMetadataContract.MajorVersionFieldId ||
                 field.FieldId == DpcmiMetadataContract.MinorVersionFieldId) &&
                entry.TargetReferences.Any(target =>
                    entry.StructureDefinition.Definition.ReferenceTargetContainsField(target, field))).ToArray());
    }

    /// <summary>
    /// Returns true for an applicable DPCMI declaration even when the read yields only a prerequisite or no value.
    /// The declared route owns both success and failure. Never fall back to another physical offset.
    /// </summary>
    public static bool TryReadCanonicalDpcmi(
        byte[] image,
        byte[]? tpImage,
        string? standardMergeAddressSpaceId,
        bool requiresSeparateTp,
        FirmwareMetadataPlanAuthority metadataAuthority,
        out DpcmiMetadataFacts? facts,
        out FirmwareMetadataPrerequisite? prerequisite)
    {
        facts = null;
        prerequisite = null;
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(metadataAuthority);
        ResolvedMetadataPlan? plan = metadataAuthority.Plan;
        if (!metadataAuthority.IsApplicable || !DeclaresDpcmi(plan))
        {
            return false;
        }

        if (image.Length == 0)
        {
            return true;
        }

        MetadataInspectionSnapshot snapshot;
        if (plan.Definition.FullImageContext is not null)
        {
            snapshot = FirmwareMetadataInspector.InspectFullImage(plan,
                new FirmwareArtifactPayload("full-image", image));
        }
        else
        {
            bool requiresTpArtifact = requiresSeparateTp || StringComparer.Ordinal.Equals(
                standardMergeAddressSpaceId,
                CompositionAddressSpaceIds.DpInput);
            FirmwareArtifactPayload[] artifacts =
            [
                .. plan.Entries
                    .Select(static entry => entry.Definition.SpaceId)
                    .Distinct(StringComparer.Ordinal)
                    .Where(spaceId =>
                        !requiresTpArtifact ||
                        tpImage is not null ||
                        !StringComparer.Ordinal.Equals(
                            spaceId,
                            CompositionAddressSpaceIds.TpInput))
                    .Select(spaceId => new FirmwareArtifactPayload(
                        spaceId,
                        StringComparer.Ordinal.Equals(
                                spaceId,
                                CompositionAddressSpaceIds.TpInput) &&
                            tpImage is not null
                                ? tpImage
                                : image)),
            ];
            snapshot = FirmwareMetadataInspector.Inspect(
                plan,
                artifacts);
        }
        if (TryProject(snapshot, out DpcmiMetadataFacts projected))
        {
            facts = projected;
        }
        else
        {
            prerequisite = snapshot.Results
                .Single(result => StringComparer.Ordinal.Equals(
                    result.PlanEntry.Definition.StructureDefinition.Definition.DefinitionId,
                    DpcmiMetadataContract.StructureId))
                .Resolution?
                .Prerequisite;
        }

        return true;
    }

    internal static bool DeclaresDpcmi([NotNullWhen(true)] ResolvedMetadataPlan? plan)
    {
        return plan?.Entries.Any(entry =>
            StringComparer.Ordinal.Equals(
                entry.Definition.StructureDefinition.Definition.DefinitionId,
                DpcmiMetadataContract.StructureId)) == true;
    }

    /// <summary>Projects exactly one successful DPCMI result.</summary>
    public static bool TryProject(
        MetadataInspectionSnapshot snapshot,
        out DpcmiMetadataFacts facts)
    {
        return TryProjectCore(snapshot, bindingId: null, out facts);
    }

    /// <summary>Projects the successful DPCMI result selected by one exact profile binding.</summary>
    public static bool TryProject(
        MetadataInspectionSnapshot snapshot,
        string bindingId,
        out DpcmiMetadataFacts facts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        return TryProjectCore(snapshot, bindingId, out facts);
    }

    private static bool TryProjectCore(
        MetadataInspectionSnapshot snapshot,
        string? bindingId,
        out DpcmiMetadataFacts facts)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        facts = null!;
        MetadataInspectionResult[] matches =
        [
            .. snapshot.Results.Where(result =>
                StringComparer.Ordinal.Equals(
                    result.PlanEntry.Definition.StructureDefinition.Definition.DefinitionId,
                    DpcmiMetadataContract.StructureId) &&
                (bindingId is null ||
                 StringComparer.Ordinal.Equals(
                     result.PlanEntry.Definition.BindingId,
                     bindingId))),
        ];
        if (matches.Length != 1 ||
            matches[0].State != MetadataInspectionState.Value ||
            matches[0].Resolution?.Resolved is not { } resolved)
        {
            return false;
        }

        var values =
            resolved.DecodedStructure.Facts.ToDictionary(
                static fact => fact.FieldId,
                static fact => fact.Value,
                StringComparer.Ordinal);
        if (!TryReadByte(
                values,
                DpcmiMetadataContract.JiraLowFieldId,
                out byte jiraLow) ||
            !TryReadByte(
                values,
                DpcmiMetadataContract.MajorVersionFieldId,
                out byte major) ||
            !TryReadByte(
                values,
                DpcmiMetadataContract.MinorVersionFieldId,
                out byte minor) ||
            !TryReadByte(
                values,
                DpcmiMetadataContract.JiraHighFieldId,
                out byte jiraHigh) ||
            minor > 0x0F ||
            jiraHigh > 0x0F)
        {
            return false;
        }

        facts = new DpcmiMetadataFacts(
            major,
            minor,
            checked((ushort)(jiraLow | (jiraHigh << 8))),
            resolved.LocatorOutcome.ResolvedRange.Range);
        return true;
    }

    private static bool TryReadByte(
        Dictionary<string, FirmwareMetadataValue> values,
        string fieldId,
        out byte value)
    {
        value = 0;
        if (!values.TryGetValue(
                fieldId,
                out FirmwareMetadataValue? metadata) ||
            metadata.Kind != FirmwareMetadataValueKind.UnsignedInteger ||
            metadata.UnsignedIntegerValue is not { } unsigned ||
            unsigned > byte.MaxValue)
        {
            return false;
        }

        value = (byte)unsigned;
        return true;
    }
}
