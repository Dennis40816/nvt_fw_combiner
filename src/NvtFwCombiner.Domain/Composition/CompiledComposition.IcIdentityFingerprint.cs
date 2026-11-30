// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompiledComposition
{
    private static string CalculateCompilationFingerprint(CompiledComposition composition)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        return details.Provenance.Context switch
        {
            IcPhysicalMapCompilationContext ic => CalculateIcPhysicalCompilationFingerprint(composition, ic),
            RuntimeReferenceReplaceV2CompilationContext runtimeReference => CalculateMapBoundV2CompilationFingerprint(composition, runtimeReference),
            RuntimeReferenceBankReplaceV2CompilationContext bankReference => CalculateMapBoundV2CompilationFingerprint(composition, bankReference),
            ResolvedMapV2CompilationContext resolvedMap => CalculateMapBoundV2CompilationFingerprint(composition, resolvedMap),
            LogicalOutputV2CompilationContext logical => CalculateLogicalOutputV2CompilationFingerprint(composition, logical),
            _ => throw new InvalidOperationException("Unknown profile-bundle-v2 compilation context."),
        };
    }

    private static void AppendCompilationSourceIdentity(StringBuilder builder, V2CompilationProvenance provenance)
    {
        if (provenance.IcIdentity is not null)
        {
            return;
        }
        AppendField(builder, "bundle.id", provenance.Bundle.BundleId);
        AppendField(builder, "bundle.version", provenance.Bundle.BundleVersion);
        AppendField(builder, "bundle.content-hash", provenance.Bundle.ContentHash);
        AppendField(builder, "bundle.trust-anchor-binding-id", provenance.Bundle.TrustAnchorBindingId);
        AppendField(builder, "profile-entry.id", provenance.ProfileEntry.EntryId);
        AppendField(builder, "profile-entry.content-hash", provenance.ProfileEntry.ContentHash);
    }

    private static void AppendLogicalSourceIdentity(StringBuilder builder, LogicalOutputV2CompilationContext context)
    {
        if (context.IcIdentity is not null)
        {
            return;
        }
        AppendField(builder, "logical.family.id", context.FamilyId);
        AppendField(builder, "logical.family.version", context.FamilyVersion);
        AppendField(builder, "logical.family.content-hash", context.FamilyContentHash);
    }

    // IC custody remains part of the compilation even after capability binding.
    // A receipt is not substituted for a semantic capability fingerprint.
    private static void AppendIcCompilationIdentity(StringBuilder builder, IcCompilationIdentity? identity)
    {
        if (identity is null)
        {
            return;
        }
        AppendField(builder, "ic.authority.kind", "embedded-ic-tree-v1");
        AppendField(builder, "ic.receipt.sha256", identity.ReceiptSha256);
        AppendField(builder, "ic.tree.h3", identity.Tree.TreeDigest);
        AppendInteger(builder, "ic.tree.file-count", identity.Tree.FileCount);
        AppendInteger(builder, "ic.tree.schema-version", identity.Tree.SchemaVersion);
        AppendField(builder, "ic.document.path", identity.SourcePath);
        AppendField(builder, "ic.document.h1", identity.SourceH1);
        AppendField(builder, "ic.binding", identity.BindingId);
        AppendField(builder, "ic.rule", identity.RuleId);
        AppendField(builder, "ic.plan", identity.PlanId);
        AppendField(builder, "ic.naming", identity.NamingId);
        AppendField(builder, "ic.unit.h3", identity.UnitH3);
        AppendField(builder, "ic.layout", identity.LayoutId);
        AppendField(builder, "ic.member", identity.MemberId);
    }

    private static string CalculateIcPhysicalCompilationFingerprint(CompiledComposition composition,
        IcPhysicalMapCompilationContext context)
    {
        StringBuilder builder = new();
        AppendField(builder, "format", "nfc.compiled-composition.ic-physical.v1");
        AppendCapabilityFingerprint(builder, composition);
        AppendV2ProfileIdentity(builder, composition);
        AppendV2CompilationAdmission(builder, composition);
        AppendField(builder, "map.id", context.MapId);
        AppendField(builder, "map.space", context.Geometry.AddressSpaceId);
        AppendInteger(builder, "map.capacity", context.Geometry.CapacityBytes);
        AppendList(builder, "map.region", context.Geometry.Regions, AppendIcPhysicalRegion);
        AppendList(builder, "map.bank", context.Banks, AppendIcBank);
        AppendInteger(builder, "topology.count", context.TopologySelection?.ChipCount ?? 0);
        AppendField(builder, "topology.label", context.TopologySelection?.Label ?? string.Empty);
        AppendField(builder, "topology.source-id", context.TopologySelection?.SourceId ?? string.Empty);
        if (context.TopologySelection is { } topology)
        {
            AppendEnum(builder, "topology.source", topology.Source);
        }
        if (context.SourceEnvelope is { } envelope)
        {
            AppendField(builder, "source-envelope.slot", envelope.SourceSlotId);
            AppendField(builder, "source-envelope.root", envelope.RootRegionId);
            AppendInteger(builder, "source-envelope.actual-length", envelope.ActualOutputLength);
            AppendField(builder, "source-envelope.warning", envelope.UnexpectedLengthIssueCode);
            AppendList(builder, "source-envelope.expected-length", envelope.ExpectedOuterLengths,
                AppendInteger);
        }
        return CompleteV2Fingerprint(builder, composition, composition.V2Details, includeDefinitionProvenance: true);
    }

    private static void AppendIcPhysicalRegion(StringBuilder builder, string prefix, FirmwareRegion region)
    {
        AppendField(builder, prefix + ".id", region.RegionId);
        AppendField(builder, prefix + ".parent", region.ParentRegionId ?? string.Empty);
        AppendEnum(builder, prefix + ".owner", region.Owner);
        AppendEnum(builder, prefix + ".kind", region.Kind);
        AppendRange(builder, prefix + ".range", region.Range);
        AppendEnum(builder, prefix + ".write", region.WriteConstraint);
        AppendInteger(builder, prefix + ".alignment", region.Alignment);
    }

    private static void AppendIcBank(StringBuilder builder, string prefix, IcPhysicalBankContext bank)
    {
        AppendField(builder, prefix + ".id", bank.BankId);
        AppendField(builder, prefix + ".region", bank.RegionId);
        AppendRange(builder, prefix + ".range", bank.Range);
    }
}
