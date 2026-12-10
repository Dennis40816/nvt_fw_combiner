using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class CompiledCompositionTests
{
    /// <summary>AB TP-firmware reuses the bank-token contract under the declared TP artifact vocabulary.</summary>
    [Fact]
    public void AbTpFirmwareNamingUsesTheBankRenderer()
    {
        CompiledOutputNamingRequirement naming = AbTpFirmwareOutput("Txxxx");

        Assert.Equal("NT{ic}_TPFW_A_{tp-a}_B_{tp-b}_{date}.bin", naming.FileNameTemplate);
        Assert.Equal(CompiledOutputNameRendererKind.AbCodeV1, naming.RendererKind);
        Assert.Equal(CompiledOutputArtifactType.TpFirmware, naming.OutputArtifactType);
        Assert.Equal(["date", "ic", "tp-a", "tp-b"], naming.TokenRequirements.Select(static token => token.TokenId));
        Assert.False(naming.IsAbFlashCode);
        Assert.False(naming.AllowsRuntimeExecution(CompositionKind.Merge));
    }

    /// <summary>The primary AB renderer remains executable while sharing bank tokens with delivery naming.</summary>
    [Fact]
    public void AbTpFirmwareNamingDoesNotChangePrimaryAbAdmission()
    {
        CompiledOutputNamingRequirement primary = new(CompiledOutputNamingRequirement.AbCodeV1Template,
            true, CompiledOutputInvalidCharacterPolicy.Reject, ["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"]);

        Assert.True(primary.IsAbFlashCode);
        Assert.True(primary.AllowsRuntimeExecution(CompositionKind.Merge));
    }

    /// <summary>A TP placeholder with different formatting cannot silently change AB names.</summary>
    [Fact]
    public void AbTpFirmwareNamingRejectsAChangedBankPlaceholder()
    {
        _ = Assert.Throws<ArgumentException>(() => AbTpFirmwareOutput("xxxx"));
    }

    private static CompiledOutputNamingRequirement AbTpFirmwareOutput(string placeholder)
    {
        return new CompiledOutputNamingRequirement(CompiledOutputNamingRequirement.AbTpFirmwareV1Template,
            false, CompiledOutputInvalidCharacterPolicy.Reject, ["date", "ic", "tp-a", "tp-b"],
            CompiledOutputNamingRequirement.TpFirmwareV1RuleId, CompiledOutputArtifactType.TpFirmware,
            [
                new CompiledOutputTokenRequirement("date", CompiledOutputTokenSourceKind.RunDateUtc, null,
                    CompiledOutputTokenMissingPolicy.Block, null),
                new CompiledOutputTokenRequirement("ic", CompiledOutputTokenSourceKind.CompiledIc, null,
                    CompiledOutputTokenMissingPolicy.Block, null),
                new CompiledOutputTokenRequirement("tp-a", CompiledOutputTokenSourceKind.Unspecified, null,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder, placeholder),
                new CompiledOutputTokenRequirement("tp-b", CompiledOutputTokenSourceKind.Unspecified, null,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder, placeholder),
            ]);
    }

    /// <summary>Typed rule sources and binding identities participate in compiled identity.</summary>
    [Fact]
    public void TypedOutputNamingAuthorityChangesCompilationFingerprint()
    {
        CompiledComposition first = CreateV2(
            outputNaming: NormalFlashCodeOutput());
        CompiledComposition changedBinding = CreateV2(
            outputNaming: NormalFlashCodeOutput(
                dpBindingId: "other-dp-inspection"));
        CompiledComposition changedSpace = CreateV2(
            outputNaming: NormalFlashCodeOutput(
                dpSpaceId: "other-source"));
        CompiledComposition changedArtifact = CreateV2(
            outputNaming: TpFirmwareOutput());

        Assert.NotEqual(
            first.CompilationFingerprint,
            changedBinding.CompilationFingerprint);
        Assert.NotEqual(
            first.CompilationFingerprint,
            changedSpace.CompilationFingerprint);
        Assert.NotEqual(
            first.CompilationFingerprint,
            changedArtifact.CompilationFingerprint);
    }

    private static CompiledOutputNamingRequirement NormalFlashCodeOutput(
        string dpBindingId = "dp-inspection",
        string dpSpaceId = "source")
    {
        return new CompiledOutputNamingRequirement(
            CompiledOutputNamingRequirement.NormalFlashCodeV1Template,
            allowOverride: true,
            CompiledOutputInvalidCharacterPolicy.Reject,
            ["date", "dp-version", "ic", "tp-version"],
            CompiledOutputNamingRequirement.NormalFlashCodeV1RuleId,
            CompiledOutputArtifactType.FlashCode,
            [
                new CompiledOutputTokenRequirement(
                    "date",
                    CompiledOutputTokenSourceKind.RunDateUtc,
                    metadataBindingId: null,
                    CompiledOutputTokenMissingPolicy.Block,
                    placeholder: null),
                new CompiledOutputTokenRequirement(
                    "dp-version",
                    CompiledOutputTokenSourceKind.DpcmiVersion,
                    dpBindingId,
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "xxxx",
                    dpSpaceId),
                new CompiledOutputTokenRequirement(
                    "ic",
                    CompiledOutputTokenSourceKind.CompiledIc,
                    metadataBindingId: null,
                    CompiledOutputTokenMissingPolicy.Block,
                    placeholder: null),
                new CompiledOutputTokenRequirement(
                    "tp-version",
                    CompiledOutputTokenSourceKind.FirmwareConfigTpVersion,
                    "tp-inspection",
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "xxxx",
                    "source"),
            ]);
    }

    private static CompiledOutputNamingRequirement TpFirmwareOutput()
    {
        return new CompiledOutputNamingRequirement(
            CompiledOutputNamingRequirement.TpFirmwareV1Template,
            allowOverride: true,
            CompiledOutputInvalidCharacterPolicy.Reject,
            ["date", "ic", "tp-version"],
            CompiledOutputNamingRequirement.TpFirmwareV1RuleId,
            CompiledOutputArtifactType.TpFirmware,
            [
                new CompiledOutputTokenRequirement(
                    "date",
                    CompiledOutputTokenSourceKind.RunDateUtc,
                    metadataBindingId: null,
                    CompiledOutputTokenMissingPolicy.Block,
                    placeholder: null),
                new CompiledOutputTokenRequirement(
                    "ic",
                    CompiledOutputTokenSourceKind.CompiledIc,
                    metadataBindingId: null,
                    CompiledOutputTokenMissingPolicy.Block,
                    placeholder: null),
                new CompiledOutputTokenRequirement(
                    "tp-version",
                    CompiledOutputTokenSourceKind.FirmwareConfigTpVersion,
                    "tp-inspection",
                    CompiledOutputTokenMissingPolicy.UsePlaceholder,
                    "xxxx",
                    "source"),
            ]);
    }
}
