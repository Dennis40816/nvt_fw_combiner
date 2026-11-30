// Copyright (c) 2026. All rights reserved.

using System.Text;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompiledComposition
{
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
}
