// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

// Serialized view facts only. The existing Domain full-image view owner must
// resolve exact canonical maps and structures before any runtime admission.
internal sealed record IcMetadataViewDeclaration(
    string Id, IcMetadataViewSource Source, string MapId, ImmutableArray<string> Members,
    long CapacityBytes, ImmutableArray<IcMetadataViewBinding> Bindings,
    ImmutableArray<string> EvidenceRefs, SourceMark Mark);

internal sealed record IcMetadataViewSource(string FamilyId, string FamilyVersion, string ContentHash);

internal sealed record IcMetadataViewBinding(
    string Id, string StructureId, ImmutableArray<FirmwareMetadataReferenceTarget> Targets,
    ImmutableArray<string> EvidenceRefs);
