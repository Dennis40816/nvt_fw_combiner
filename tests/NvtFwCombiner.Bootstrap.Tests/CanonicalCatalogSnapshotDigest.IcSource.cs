// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

internal sealed partial class CanonicalCatalogSnapshotDigest
{
    private static void WriteIcIdentity(CanonicalTextWriter writer, string prefix, IcCompilationIdentity identity)
    {
        IcSourceReceipt receipt = identity.Receipt;
        writer.Line(prefix + ".receipt-sha256", receipt.ReceiptSha256);
        writer.Line(prefix + ".tree.digest", receipt.Tree.TreeDigest);
        writer.Line(prefix + ".tree.file-count", receipt.Tree.FileCount);
        writer.Line(prefix + ".tree.schema-version", receipt.Tree.SchemaVersion);
        writer.Line(prefix + ".source-path", receipt.SourcePath);
        writer.Line(prefix + ".source-h1", receipt.SourceH1);
        writer.Line(prefix + ".binding-id", identity.BindingId);
        writer.Line(prefix + ".rule-id", identity.RuleId);
        writer.Line(prefix + ".plan-id", identity.PlanId);
        writer.Line(prefix + ".naming-id", identity.NamingId);
        writer.Line(prefix + ".unit-h3", receipt.UnitH3);
        writer.Line(prefix + ".layout-id", identity.LayoutId);
        writer.Line(prefix + ".member-id", identity.MemberId);
    }

    private static void WriteIcProvenance(CanonicalTextWriter writer, string prefix,
        V2CompilationProvenance provenance, IcCompilationIdentity identity)
    {
        WriteIcIdentity(writer, prefix + ".ic-identity", identity);
        writer.Line(prefix + ".context.kind", provenance.Context.GetType().Name);
        writer.Line(prefix + ".context.member-id", provenance.Context.MemberId);
        writer.Line(prefix + ".context.mode-id", provenance.Context.ModeId);
        WriteRetainedMap(writer, prefix + ".resolved-map", provenance.RetainedResolvedMap);
        if (provenance.Context is IcPhysicalMapCompilationContext physical)
        {
            WriteIcPhysicalMap(writer, prefix + ".physical-map", physical);
        }
    }

    private static void WriteRetainedMap(CanonicalTextWriter writer, string prefix,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? resolved)
    {
        writer.Line(prefix, resolved is null ? "absent" : "present");
        if (resolved is not null)
        {
            writer.Line(prefix + ".fingerprint", resolved.ResolutionFingerprint);
            WriteImageMap(writer, prefix + ".image-map", resolved.ImageMap);
        }
    }

    private static void WriteIcPhysicalMap(CanonicalTextWriter writer, string prefix,
        IcPhysicalMapCompilationContext physical)
    {
        writer.Line(prefix + ".map-id", physical.MapId);
        writer.Line(prefix + ".address-space", physical.Geometry.AddressSpaceId);
        writer.Line(prefix + ".capacity-bytes", physical.Geometry.CapacityBytes);
        WriteRegions(writer, prefix, physical.Geometry.Regions);
        writer.Line(prefix + ".metadata-map", physical.MetadataMap is null ? "absent" : "present");
        if (physical.MetadataMap is { } map)
        {
            WriteImageMap(writer, prefix + ".metadata-map", map);
        }
    }
}
