using System.Text;
using static NvtFwCombiner.Domain.Firmware.FirmwareFingerprintWriter;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class CompiledComposition
{
    private const string LogicalOutputV2FingerprintFormat = "nfc.compiled-composition.profile-v2-logical-output.v1";
    private const string CapabilityBoundLogicalOutputV2FingerprintFormat =
        "nfc.compiled-composition.profile-v2-logical-output.v3";

    private static string CalculateLogicalOutputV2CompilationFingerprint(
        CompiledComposition composition,
        LogicalOutputV2CompilationContext context)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        V2CompilationProvenance provenance = details.Provenance;
        bool capabilityBound = composition.CapabilityFingerprint is not null;
        var builder = new StringBuilder();
        AppendField(
            builder,
            "format",
            !capabilityBound
                ? LogicalOutputV2FingerprintFormat
                : CapabilityBoundLogicalOutputV2FingerprintFormat);
        AppendCapabilityFingerprint(builder, composition);
        if (capabilityBound)
        {
            AppendV2CompilationAdmission(builder, composition);
        }
        else
        {
            AppendV2ProfileIdentity(builder, composition);
            AppendV2ProfileAdmission(builder, composition, provenance);
        }
        AppendLogicalSourceIdentity(builder, context);
        AppendField(builder, "logical.member", context.MemberId);
        AppendField(builder, "logical.mode", context.ModeId);
        return CompleteV2Fingerprint(
            builder,
            composition,
            details,
            includeDefinitionProvenance: !capabilityBound);
    }
}
