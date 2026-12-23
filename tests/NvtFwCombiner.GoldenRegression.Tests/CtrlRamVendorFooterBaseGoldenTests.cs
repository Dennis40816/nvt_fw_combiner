// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.GoldenRegression.Tests;

/// <summary>Compares a footer-bearing CtrlRAM Replace Base against committed Golden bytes.</summary>
[Collection(nameof(GoldenHostCatalogReloadSerialGroup))]
public sealed class CtrlRamVendorFooterBaseGoldenTests
{
    /// <summary>Replacing a declared INX Base preserves the Golden payload and recomputes its footer.</summary>
    [Fact]
    public async Task InxFooterBaseProducesCompleteGoldenOutputWithRecomputedFooter()
    {
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(ExperienceIds.CtrlRamReplace,
            "nt51923-fw141-single-auto-prj-662-20260717");
        string ArtifactPath(string artifactId)
        {
            return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(goldenCase, artifactId));
        }

        byte[] expectedPayload = File.ReadAllBytes(ArtifactPath("expected-output"));
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("base.bin",
                AppendInxFooter(expectedPayload, new DateTime(2026, 12, 16, 12, 34, 56))),
            ["replace-ctrlram-normal"] = ArtifactPath("postbuild-normal-ctrlram"),
            ["replace-ctrlram-mp"] = ArtifactPath("postbuild-mp-ctrlram"),
            ["replace-ctrlram-nf"] = ArtifactPath("postbuild-nf-ctrlram"),
            ["replace-ctrlram-vn"] = ArtifactPath("postbuild-vn-ctrlram"),
        };
        CompositionRunResult result = (await BuildAsync(workspace, "NT51923", paths)).Result;
        // Only the captured run time comes from the report, never the generated payload or footer.
        DateTime localRunTime = result.Report.StartedAtUtc.LocalDateTime;
        byte[] actual = File.ReadAllBytes(Assert.IsType<string>(result.CommittedOutputId));
        byte[] payload = actual[..^16];
        // The hash is the output of this case without a footer, already locked by
        // Nt51923CtrlRamFw141EvidenceTests. It differs from the owner output in 16 approved CRC bytes.
        Assert.Equal("4759a8e87ad7ff8a8e41ae91af6f0d05a847659ffbf06f3864d1ca093453da38",
            Convert.ToHexStringLower(SHA256.HashData(payload)));
        Assert.Equal(16, CanonicalGoldenTestData.AssertAllowedByteDifferences(
            goldenCase, expectedPayload, payload).DifferenceCount);
        GoldenAssert.AssertEqualsGolden(AppendInxFooter(payload, localRunTime), actual);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(actual)), result.OutputSha256);
    }

    /// <summary>
    /// A damaged INX AB Reference is restored to the complete output that the AB Merge Golden and the vendor tool define.
    /// </summary>
    [Theory]
    [InlineData(AbCtrlRamBankSelection.A, 0)]
    [InlineData(AbCtrlRamBankSelection.B, 0x40000)]
    public async Task InxFooterAbReferenceRestoresCompleteOutputWithRecomputedFooter(
        AbCtrlRamBankSelection selection, int bankStart)
    {
        // One NT51929 bank and its normal-ctrlram, profiles/ic-files/parts/nt51929.facts.yaml.
        const int bankLength = 0x40000;
        const int normalStart = 0x21B90;
        const int normalLength = 0x4A00;
        byte[] golden = File.ReadAllBytes(
            CanonicalGoldenTestData.ArtifactPath("ab-merge", "NT51929", "expected-output", "t05-d06"));
        byte[] damaged = [.. golden];
        damaged[bankStart + normalStart] ^= 0x5A;
        using TempWorkspace workspace = TempWorkspace.Create();
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("base.bin",
                AppendInxFooter(damaged, new DateTime(2026, 12, 16, 12, 34, 56))),
            ["replace-ctrlram-normal"] = workspace.Write("normal.bin",
                golden.AsSpan(bankStart + normalStart, normalLength).ToArray()),
        };

        BuiltCtrlRam built = await BuildAsync(workspace, "NT51929", paths, new AbCtrlRamDraftState(selection));

        // Expected payload: the committed Golden, with the selected bank run through the vendor tool outside the AB
        // path. The invocation settings still come from the compiled bank profile.
        IcReferenceBankCompilationContext context = Assert.IsType<IcReferenceBankCompilationContext>(
            built.Accepted.ExactCapability!.CompiledComposition.V2Details.Provenance.PhysicalContext.BankReference);
        ExternalProcessorInvocation invocation = Assert.Single(context.Banks).LocalComposition.Plan.OrderedOperations
            .Single(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor)
            .ExternalProcessorInvocation!;
        byte[] bank = golden.AsSpan(bankStart, bankLength).ToArray();
        MoveHeaderAddresses(bank, -bankStart);
        ExternalProcessorResult processed = await built.Processor.TransformAsync(
            new ExternalProcessorRequest($"ab-footer-bank-{Guid.NewGuid():N}", invocation.ProcessorId, invocation.ToolBindingId,
                bank, invocation.AllowedWriteRanges, IcNumberSelection.FromToken("single"),
                resolvedIcCount: 1, protocolPlan: invocation.ProtocolPlan),
            TestContext.Current.CancellationToken);
        Assert.True(processed.Succeeded, string.Join(" | ", processed.Issues.Select(static issue => issue.Code)));
        byte[] processedBank = processed.OutputBytes.ToArray();
        MoveHeaderAddresses(processedBank, bankStart);
        byte[] expectedPayload = [.. golden];
        processedBank.CopyTo(expectedPayload, bankStart);

        // The tool rewrites header CRC words and their copies, and nothing else. The Golden manifest records
        // the same for bank A.
        int[] rewritten = [.. Enumerable.Range(0, golden.Length).Where(offset => golden[offset] != expectedPayload[offset])];
        Assert.NotEmpty(rewritten);
        Assert.All(rewritten, offset => Assert.Contains(offset - bankStart, HeaderCrcOffsets));
        DateTime localRunTime = built.Result.Report.StartedAtUtc.LocalDateTime;
        byte[] actual = File.ReadAllBytes(Assert.IsType<string>(built.Result.CommittedOutputId));
        byte[] expected = AppendInxFooter(expectedPayload, localRunTime);
        Assert.Equal(expected.Length, actual.Length);
        // Report only the offset: this repository is public and a collection assertion would print firmware bytes.
        int matching = expected.AsSpan().CommonPrefixLength(actual);
        Assert.True(matching == expected.Length, $"The output differs from the expected bytes at offset 0x{matching:X5}.");
    }

    private static readonly int[] HeaderCrcOffsets =
    [
        .. Enumerable.Range(0x7100, 4), .. Enumerable.Range(0x7118, 4),
        .. Enumerable.Range(0x27FF0, 4), .. Enumerable.Range(0x28008, 4),
    ];

    private static void MoveHeaderAddresses(byte[] bank, int delta)
    {
        foreach (int offset in new[] { 0x7164, 0x7168, 0x716C })
        {
            Span<byte> field = bank.AsSpan(offset, sizeof(uint));
            BinaryPrimitives.WriteUInt32LittleEndian(field,
                checked((uint)(BinaryPrimitives.ReadUInt32LittleEndian(field) + delta)));
        }
    }

    private sealed record BuiltCtrlRam(
        ActiveSessionSnapshot Accepted, CompositionRunResult Result, IExternalProcessor Processor);

    private static async Task<BuiltCtrlRam> BuildAsync(
        TempWorkspace workspace, string icId, Dictionary<string, string> paths, CtrlRamAuthoringDraftState? draft = null)
    {
        CompositionHostServices host = CompositionHostServices.Create(
            new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools")),
            workspace.PathFor("state"));
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Assert.True(host.Catalog.Reload(cancellationToken).Succeeded);
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null, cancellationToken)).Succeeded);
        CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), icId, "single", paths,
            paths.ToDictionary(static pair => pair.Key, static pair => File.ReadAllBytes(pair.Value), StringComparer.Ordinal),
            draft);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Code)));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(accepted.ExactCapability);
        ExternalProcessorEnvironmentLease runtime = host.ExternalEnvironment.AcquireCurrent();
        CapabilityActionReadinessSnapshot readiness = await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
            CapabilityAdmissionSnapshot.FromResolvedCapability(capability, accepted.AuthoringRevision),
            accepted.InputSlotStatuses.Select(static status => new CapabilityChildReadiness(status.SlotId, ResolvedChildReadiness.Ready)),
            RuntimeDependencyReadinessRequest.FromResolvedCapability(capability, accepted.AuthoringRevision),
            runtime.ReadinessProvider, runtime.Generation, host.ExternalEnvironment.IsCurrent, cancellationToken);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted,
                new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))),
                actionReadiness: readiness),
            new CompositionRunProgressFeed(), cancellationToken));
        // Codes only: the whole report holds the bytes of each changed range.
        Assert.True(result.Succeeded, string.Join(" | ", result.Report.Issues.Select(static issue => issue.Code)));
        return new(accepted, result, Assert.IsType<IExternalProcessor>(runtime.Processor, exactMatch: false));
    }

    private static byte[] AppendInxFooter(byte[] payload, DateTime localTime)
    {
        // profiles/ic-files/catalog/vendor-options.yaml declares these NT51923 and NT51929 routes.
        // tools/integrity-methods.yaml declares 0x04: SHA-256 digest-first4, covering the whole
        // payload; its 16-byte layout is BCD date/time, method, value4, zero4.
        return [.. payload,
            Bcd(localTime.Year / 100), Bcd(localTime.Year % 100), Bcd(localTime.Month), Bcd(localTime.Day),
            Bcd(localTime.Hour), Bcd(localTime.Minute), Bcd(localTime.Second), 4,
            .. SHA256.HashData(payload).AsSpan(0, 4), 0, 0, 0, 0];
    }

    private static byte Bcd(int value)
    {
        return (byte)(((value / 10) << 4) | (value % 10));
    }
}
