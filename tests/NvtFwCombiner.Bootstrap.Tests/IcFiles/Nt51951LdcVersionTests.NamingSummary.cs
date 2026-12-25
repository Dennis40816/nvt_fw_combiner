// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

public sealed partial class Nt51951LdcVersionTests
{
    /// <summary>Primary overrides retain the automatic name, ordered token provenance and delivery names.</summary>
    [Theory]
    [InlineData(false, "absent", null)]
    [InlineData(false, "present", "80")]
    [InlineData(false, "disabled", null)]
    [InlineData(false, "unreadable", "xx")]
    [InlineData(true, "absent", null)]
    [InlineData(true, "present", "80")]
    [InlineData(true, "disabled", null)]
    [InlineData(true, "unreadable", "xx")]
    public void LdcNamingSummaryPreservesNamesAndSources(bool ab, string state, string? expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(state);
        IcBuiltInFirmwareSource source = state == "disabled"
            ? IcTreeResourceFixture.TurnedOff("NfcLdcVersionNaming", "[\"naming\"]", "[\"NT51951\"]")
            : products.DynamicSource;
        CapabilityRouteIdentity identity = new("NT51951", ab ? ExperienceIds.AbMerge : ExperienceIds.StandardMerge,
            "selector-free", ab ? "nt51951-ab-merge-1024k" : "nt51951-standard-merge-512k");
        Dictionary<string, byte[]> inputs = NamingInputs(ab, state != "absent");
        FirmwareArtifactPayload[] captures = [.. inputs.Select(static pair => new FirmwareArtifactPayload(pair.Key, pair.Value))];
        CanonicalCompiledRoute route = source.Compilation.CompileMapBoundPublication(identity,
            ab ? 0x100000 : 0x80000, captures, [.. inputs.Keys], null, null).Require();
        CompiledComposition composition = route.Composition;
        CompiledOutputNamingRequirement naming = composition.V2Details.OutputNamingRequirement;
        ResolvedMetadataPlan plan = route.MetadataPlan.Resolve(new ResolutionToken("ldc-summary"));
        MetadataInspectionSnapshot snapshot = FirmwareMetadataInspector.Inspect(new MetadataInspectionRequest(plan, 7, captures));
        if (state == "unreadable")
        {
            // Keep the authorized binding and input identity while isolating a failed version decode.
            snapshot = new(plan.ResolutionToken, 7, snapshot.ArtifactIdentities, snapshot.Results.Select(static result =>
                result.PlanEntry.Definition.BindingId == "ldc-version-display"
                    ? new MetadataInspectionResult(result.PlanEntry, MetadataInspectionState.Invalid, null,
                        ResolvedChildReadiness.Blocked, null)
                    : result));
        }
        if (state == "disabled")
        {
            Assert.Equal((byte)0x80, LdcVersionMetadataProjector.Read(snapshot));
            _ = Assert.Throws<ArgumentException>("inspection", () => new CompositionRunRequest("no-inspection", composition,
                inputs.Keys.Select(id => AcceptedSessionExecutionInputs.CreateCompiledBinding(composition, id, id + ".bin")),
                naming.FileNameTemplate));
        }

        bool inspected = !ab || state != "absent";
        AcceptedOutputNamingInspection? accepted = inspected
            ? new(identity.RouteId, composition.CompilationFingerprint, plan, snapshot) : null;
        OutputNamingAdmissionIdentity? admission = inspected
            ? new(identity.RouteId, composition.CompilationFingerprint, plan.ResolutionToken, 7) : null;
        InputArtifactSummary[] summaries = ab ? BankSummaries(composition, inputs) : Summaries(captures);
        CompiledOutputNamingRequirement? tpFirmware = ab
            ? source.ReadAbAuthoringDefinition(identity).Require().TpFirmwareNaming : null;
        string suffix = expectedVersion is null ? "" : "L" + expectedVersion;
        string automatic = ab
            ? $"NT51951_FlashCode_A_D8900T8100_B_DAB00T4200{suffix}_20261211.bin"
            : $"NT51951_FlashCode_D8900T8100{suffix}_20261211.bin";
        string original = ab ? "NT{ic}_FlashCode_A_{dp-a}{tp-a}_B_{dp-b}{tp-b}_{date}.bin"
            : "{ic}_FlashCode_D{dp-version}T{tp-version}_{date}.bin";
        string template = expectedVersion is null ? original : ab
            ? "NT{ic}_FlashCode_A_{dp-a}{tp-a}_B_{dp-b}{tp-b}L{ldc-version}_{date}.bin"
            : "{ic}_FlashCode_D{dp-version}T{tp-version}L{ldc-version}_{date}.bin";
        string[] required = ab ? ["date", "dp-a", "dp-b", "ic", "tp-a", "tp-b"] : ["date", "dp-version", "ic", "tp-version"];
        Assert.Equal(original, naming.FileNameTemplate);
        Assert.Equal(required, naming.TokenRequirements.Select(static token => token.TokenId));
        OutputNamingAdmissionSummary? expectedAdmission = ab ? null
            : new(identity.RouteId, composition.CompilationFingerprint, "ldc-summary", 7);
        OutputNamingTokenSummary[] tokens = ExpectedTokens(ab, expectedVersion, summaries);
        Assert.Empty(composition.V2Details.AdditionalDeliveries);

        string?[] overrides = [null, "custom.bin"];
        foreach (string? custom in overrides)
        {
            OutputNameResolution result = CompiledOutputNameResolver.Resolve(composition, custom ?? naming.FileNameTemplate,
                custom is not null, accepted, admission, inputs, summaries, NamingDate);
            OutputNamingSummary summary = Assert.IsType<OutputNamingSummary>(result.Summary);
            Assert.Equal(ab ? "ab-code-v1" : "normal-flashcode-v1", summary.RendererKind);
            Assert.Equal(template, summary.Template);
            Assert.Equal(automatic, summary.AutomaticFileName);
            Assert.Equal(custom ?? automatic, summary.ActualFileName);
            Assert.Equal(summary.ActualFileName, result.FileName);
            Assert.Equal(custom is not null, summary.IsExplicitOverride);
            Assert.Equal("run-date-local", summary.DateSource);
            Assert.Equal(NamingDate, summary.ResolvedAtUtc);
            Assert.Equal(expectedAdmission, summary.Admission);
            Assert.Equal(tokens, summary.Tokens);
            if (ab && state == "unreadable")
            {
                Assert.Equal("output-naming.metadata-unknown", Assert.Single(result.Issues).Code);
                Assert.Equal("ldc-version", Assert.Single(result.IssueCauses!).TokenId);
            }
            else
            {
                Assert.Empty(result.Issues);
            }

            CompositionOutputPreparation preparation = new(new CompositionOutputNamePreview(result, [], []), []);
            Assert.Equal(ab ? automatic[..^4] : "NT51951_D8900T8100_20261211",
                CompositionOutputBundleProposer.CreateFolderName(identity.WorkflowId, preparation));
            if (ab)
            {
                Assert.NotNull(tpFirmware);
                Assert.False(tpFirmware.AllowOverride);
                Assert.Equal("NT{ic}_TPFW_A_{tp-a}_B_{tp-b}_{date}.bin", tpFirmware.FileNameTemplate);
                Assert.Equal("NT51951_TPFW_A_T8100_B_T4200_20261211.bin",
                    CompiledOutputNameResolver.ResolveAbTpFirmwareFileName(tpFirmware, summary));
            }
        }
    }

    private static Dictionary<string, byte[]> NamingInputs(bool ab, bool selected)
    {
        byte[] dp = new byte[ab ? 0x100000 : 0x80000];
        dp[0x5017] = 0x89;
        byte[] tp = AbMergeFormatRuntimeTests.CreateTp(0x84, 1);
        tp[0x36000] = 0x81;
        tp[0x36001] = 0x7E;
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [ab ? "dp-ab-input" : "dp-input"] = dp,
            [ab ? "tp-a-input" : "tp-input"] = tp,
        };
        if (ab)
        {
            dp[0x84017] = 0xAB;
            inputs["tp-b-input"] = AbMergeFormatRuntimeTests.CreateTp(0x84, 1);
        }
        if (selected)
        {
            byte[] ldc = new byte[ab ? 0xE1000 : 0x5E000];
            ldc[0x4320A] = 0x80;
            inputs["ldc-input"] = ldc;
        }
        return inputs;
    }

    private static InputArtifactSummary[] BankSummaries(CompiledComposition composition, Dictionary<string, byte[]> inputs)
    {
        return [.. inputs.Select(pair =>
        {
            CompiledInputArtifactInspectionResult inspection =
                CompiledInputArtifactInspectionService.Inspect(composition, pair.Key, pair.Value);
            return new InputArtifactSummary(pair.Key, pair.Key, pair.Value.Length, inspection.ActualSha256,
                executionSnapshot: inspection.ExecutionSnapshot)
            {
                ObservedVersions = CompiledInputArtifactObservationService.Observe(
                    composition, pair.Key, pair.Value, inspection).Versions,
            };
        })];
    }

    private static OutputNamingTokenSummary[] ExpectedTokens(bool ab, string? version, InputArtifactSummary[] inputs)
    {
        string Hash(string id)
        {
            InputArtifactSummary input = inputs.Single(item => item.AddressSpaceId == id);
            return input.ExecutionSnapshot?.AcceptedSha256 ?? input.Sha256;
        }

        List<OutputNamingTokenSummary> tokens = [new("ic", ab ? "51951" : "NT51951", true, null, null, "compiled-profile")];
        if (ab)
        {
            tokens.Add(new("dp-a", "D8900", true, "dp-ab-input", Hash("dp-ab-input"),
                "profile-cmi-reg16-18;reg16=0x00;reg17=0x89;reg18=0x00;jira=0"));
            tokens.Add(new("tp-a", "T8100", true, "tp-a-input", Hash("tp-a-input"), "fwconfig-backup"));
            tokens.Add(new("dp-b", "DAB00", true, "dp-ab-input", Hash("dp-ab-input"),
                "profile-cmi-reg16-18;reg16=0x00;reg17=0xAB;reg18=0x00;jira=0"));
            tokens.Add(new("tp-b", "T4200", true, "tp-b-input", Hash("tp-b-input"), "fwconfig-backup"));
        }
        else
        {
            tokens.Add(new("dp-version", "8900", true, "dp-input", Hash("dp-input"), "canonical-dpcmi"));
            tokens.Add(new("tp-version", "8100", true, "tp-input", Hash("tp-input"), "canonical-firmware-config-general-parameters"));
        }
        tokens.Add(new("date", "20261211", true, null, null, "run-date-local"));
        if (version is not null)
        {
            tokens.Add(new("ldc-version", version, version != "xx", "ldc-input", Hash("ldc-input"), "canonical-ldc-version"));
        }
        return [.. tokens];
    }
}
