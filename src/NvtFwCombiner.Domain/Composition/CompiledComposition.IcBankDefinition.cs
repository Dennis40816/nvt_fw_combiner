// Copyright (c) 2026. All rights reserved.

using System.Text;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Domain.Composition;

// Definition-only inputs to the existing IC serializer. No captured bytes,
// executable composition, promotion or synthetic firmware identity is needed.
internal sealed record IcBankDefinitionSource(string ProfileId, string ProfileVersion, IcPhysicalMapCompilationContext Context)
{
    internal static IcBankDefinitionSource FromComposition(CompiledComposition composition)
    {
        return new(composition.V2Details.ProfileId, composition.V2Details.ProfileVersion,
            composition.V2Details.Provenance.Context as IcPhysicalMapCompilationContext ??
                throw new ArgumentException("An IC bank definition requires its IC physical source.", nameof(composition)));
    }
}

public sealed partial class CompiledComposition
{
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
}
