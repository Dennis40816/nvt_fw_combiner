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
        AppendField(builder, "format", "nfc.compiled-composition.ic-physical.v2");
        AppendCapabilityFingerprint(builder, composition);
        AppendV2ProfileIdentity(builder, composition);
        AppendV2CompilationAdmission(builder, composition);
        AppendField(builder, "map.id", context.MapId);
        AppendField(builder, "map.display-name", context.DisplayName ?? string.Empty);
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
            AppendField(builder, "source-envelope.template-map", envelope.LayoutTemplateMapId);
            AppendInteger(builder, "source-envelope.template-capacity", envelope.LayoutTemplateCapacity);
            AppendField(builder, "source-envelope.slot", envelope.SourceSlotId);
            AppendField(builder, "source-envelope.root", envelope.RootRegionId);
            AppendInteger(builder, "source-envelope.actual-length", envelope.ActualOutputLength);
            if (envelope.ActualSourceLength != envelope.ActualOutputLength)
            {
                AppendInteger(builder, "source-envelope.source-length", envelope.ActualSourceLength);
            }
            AppendField(builder, "source-envelope.warning", envelope.UnexpectedLengthIssueCode);
            AppendList(builder, "source-envelope.expected-length", envelope.ExpectedOuterLengths,
                AppendInteger);
        }
        AppendInteger(builder, "topology.requirement.present", context.TopologyRequirement is null ? 0 : 1);
        if (context.TopologyRequirement is { } requirement)
        {
            AppendEnum(builder, "topology.requirement.kind", requirement.Kind);
            AppendInteger(builder, "topology.requirement.minimum", requirement.MinimumChipCount ?? 0);
            AppendInteger(builder, "topology.requirement.maximum", requirement.MaximumChipCount ?? 0);
            AppendInteger(builder, "topology.requirement.exact", requirement.ExactChipCount ?? 0);
        }
        AppendInteger(builder, "nvt-end-flag.resolved", context.NvtEndFlagResolution.Succeeded ? 1 : 0);
        if (context.NvtEndFlagResolution.SearchArea is { } searchArea)
        {
            AppendField(builder, "nvt-end-flag.search.space", searchArea.AddressSpaceId);
            AppendRange(builder, "nvt-end-flag.search.range", searchArea.Range);
        }

        if (context.NvtEndFlagResolution.EndFlag is { } endFlag)
        {
            AppendField(builder, "nvt-end-flag.space", endFlag.Position.AddressSpaceId);
            AppendRange(builder, "nvt-end-flag.range", endFlag.Position.Range);
        }
        AppendInteger(builder, "runtime-reference.allows-conditional-processor", context.AllowsConditionalProcessor ? 1 : 0);
        AppendStringList(builder, "runtime-reference.processor-write-view", context.ProcessorWriteViewIds);
        AppendList(builder, "runtime-reference.artifact", context.CapturedArtifacts, static (writer, prefix, artifact) =>
        {
            AppendField(writer, prefix + ".id", artifact.ArtifactId);
            AppendField(writer, prefix + ".sha256", artifact.Sha256);
            AppendInteger(writer, prefix + ".length", artifact.LengthBytes);
        });
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap.AppendMetadataStructures(
            builder, context.ResolvedMetadataStructures, includeDefinitionIdentity: true);
        if (context.BankReference is { } bankReference)
        {
            AppendIcBankReferenceContext(builder, bankReference);
        }
        return CompleteV2Fingerprint(builder, composition, composition.V2Details, includeDefinitionProvenance: true);
    }

    internal static string CalculateIcBankDefinitionFingerprint(IcCompilationIdentity identity,
        CompiledComposition layout, CompiledComposition local, ByteRange localRange,
        BankReferenceFinalizationKind finalizationKind)
    {
        return CalculateIcBankDefinitionFingerprint(identity, IcBankDefinitionSource.FromComposition(layout),
            IcBankDefinitionSource.FromComposition(local), localRange, finalizationKind);
    }

    internal static string CalculateIcBankDefinitionFingerprint(IcCompilationIdentity identity,
        IcBankDefinitionSource layout, IcBankDefinitionSource local, ByteRange localRange,
        BankReferenceFinalizationKind finalizationKind)
    {
        StringBuilder builder = new();
        AppendField(builder, "format", "nfc.ic-bank-definition.v1");
        AppendIcCompilationIdentity(builder, identity);
        AppendDefinition("layout", layout);
        AppendDefinition("local", local);
        AppendRange(builder, "local.range", localRange);
        AppendEnum(builder, "finalization", finalizationKind);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));

        void AppendDefinition(string prefix, IcBankDefinitionSource source)
        {
            AppendField(builder, "parent", prefix);
            AppendIcCompilationIdentity(builder, source.Context.IcIdentity);
            AppendField(builder, prefix + ".profile", source.ProfileId);
            AppendField(builder, prefix + ".version", source.ProfileVersion);
            AppendField(builder, prefix + ".map", source.Context.MapId);
            AppendField(builder, prefix + ".space", source.Context.Geometry.AddressSpaceId);
            AppendInteger(builder, prefix + ".capacity", source.Context.CapacityBytes);
            AppendList(builder, prefix + ".regions", source.Context.Geometry.Regions, AppendIcPhysicalRegion);
        }
    }

    private static void AppendIcBankReferenceContext(StringBuilder builder, IReferenceBankCompilationContext context)
    {
        AppendField(builder, "bank-reference.definition", context.DefinitionContentHash);
        AppendInteger(builder, "bank-reference.capacity", context.BankCapacityBytes);
        AppendRange(builder, "bank-reference.local-range", context.LocalBankRange);
        AppendEnum(builder, "bank-reference.finalization", context.FinalizationKind);
        AppendField(builder, "bank-reference.layout", context.LayoutComposition.CompilationFingerprint);
        AppendField(builder, "bank-reference.input.id", context.Reference.ArtifactId);
        AppendField(builder, "bank-reference.input.sha256", context.Reference.Sha256);
        AppendInteger(builder, "bank-reference.input.length", context.Reference.LengthBytes);
        AppendList(builder, "bank-reference.bank", context.Banks, static (writer, prefix, bank) =>
        {
            AppendField(writer, prefix + ".id", bank.BankId);
            AppendField(writer, prefix + ".workspace", bank.WorkspaceId);
            AppendRange(writer, prefix + ".output", bank.OutputRange);
            AppendField(writer, prefix + ".reference.id", bank.Reference.ArtifactId);
            AppendField(writer, prefix + ".reference.sha256", bank.Reference.Sha256);
            AppendInteger(writer, prefix + ".reference.length", bank.Reference.LengthBytes);
            AppendField(writer, prefix + ".parent", bank.LocalComposition.CompilationFingerprint);
        });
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
