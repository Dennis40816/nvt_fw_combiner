// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

public sealed partial record CanonicalCapabilityCompilationContract
{
    /// <summary>A retained reader attempted to cross the publication's firmware source boundary.</summary>
    public const string SourceMismatchIssueCode = "capability.compilation.source-mismatch";

    /// <summary>The actual IC publication tree; null identifies the retained V2 source.</summary>
    public IcTreeSourceIdentity? IcSourceTree { get; init; }

    /// <summary>Explicit publication input for the canonical Customized Merge family binding.</summary>
    public string? DeclaredLogicalFamilyId { get; }

    internal void ValidateCompilation(
        CapabilityRouteIdentity identity,
        CompiledComposition composition,
        MetadataPlanDefinition metadataPlan,
        RuntimeReferenceCompilationProof? runtimeReferenceProof,
        MemoryLayout.MemoryLayoutContextMap? memoryLayoutContext = null)
    {
        // Retain the shared binding refusal before checking the metadata's additional IC authority.
        ValidateCompilationBindings(identity, composition, metadataPlan, runtimeReferenceProof, memoryLayoutContext);
        ValidateIcMetadataSource(composition.V2Details.Provenance, metadataPlan);
    }

    internal void ValidateCompilationSource(V2CompilationProvenance provenance)
    {
        // Check source authority before comparing profile, bundle, metadata or bank identities.
        // A retained V2 reader cannot turn its artifact into an IC publication.
        if (IcSourceTree != provenance.IcIdentity?.Tree)
        {
            throw new CompilationContextRefusalException(SourceMismatchIssueCode,
                "The compiled artifact and its publication require the same firmware source and IC tree.", nameof(provenance));
        }
    }

    private string GetLogicalFamilyBinding(LogicalOutputV2CompilationContext context)
    {
        return context.IcIdentity is null ? context.FamilyId : DeclaredLogicalFamilyId ??
            throw new CompilationContextRefusalException("capability.logical-family-binding.missing",
                "IC Customized Merge requires the publication's declared logical family binding.", nameof(context));
    }

    private void ValidateIcMetadataSource(V2CompilationProvenance provenance, MetadataPlanDefinition plan)
    {
        if (provenance.IcIdentity is not { } identity)
        {
            if (plan.SourceIdentity?.IcIdentity is not null || plan.Entries.Any(static entry => entry.IcContext is not null))
            {
                throw new CompilationContextRefusalException("compilation.context.family-required",
                    "V2 metadata must retain its canonical firmware family.", nameof(plan));
            }
            return;
        }
        if ((plan.SourceIdentity is { } source && !HasSameIcSnapshot(identity, source.IcIdentity)) ||
            plan.Entries.Any(entry => !HasSameIcSnapshot(identity, entry.IcContext?.IcIdentity) ||
                (provenance.Context is IPhysicalCompilationContext physical && !entry.MatchesCompilationContext(physical) &&
                 !IsDeclaredReportMetadata(entry, plan.SourceIdentity))))
        {
            throw new ArgumentException("Metadata must retain the exact compiled IC source snapshot and declared map binding.", nameof(plan));
        }
    }

    private bool IsDeclaredReportMetadata(MetadataPlanEntry entry, MetadataPlanSourceIdentity? source)
    {
        return source is not null && entry.Purposes.Contains(MetadataReferencePurpose.ReportClassification) &&
            !entry.Purposes.Contains(MetadataReferencePurpose.OutputNaming) &&
            _semanticBindingIds.Contains($"report-metadata-map:{entry.ImageMap.MapId}", StringComparer.Ordinal) &&
            _semanticBindingIds.Contains($"report-metadata-profile:{source.ProfileId}@{source.ProfileVersion}", StringComparer.Ordinal) &&
            _semanticBindingIds.Contains($"report-metadata-bundle:{source.TrustedDefinitionSha256}", StringComparer.Ordinal);
    }

    private static bool HasSameIcSnapshot(IcCompilationIdentity identity, IcCompilationIdentity? source)
    {
        return source is not null && source.ReceiptSha256 == identity.ReceiptSha256 &&
            source.Tree == identity.Tree && source.UnitH3 == identity.UnitH3 && source.MemberId == identity.MemberId;
    }
}
