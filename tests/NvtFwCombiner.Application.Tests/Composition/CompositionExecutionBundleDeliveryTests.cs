using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Composition;

/// <summary>Tests immutable accepted source evidence retained for atomic delivery.</summary>
public sealed class CompositionExecutionBundleDeliveryTests
{
    /// <summary>A name edit preserves all accepted delivery facts and the canonical suggestion.</summary>
    [Fact]
    public void AdditionalNameOverrideRetainsCanonicalPlanAndIsImmutable()
    {
        CompositionAdditionalDeliveryPlan original = new("profile", "delivery", new ByteRange(0, 4), "automatic.bin");
        CompositionAdditionalDeliveryPlan edited = original.WithFileName("customer.bin");
        Assert.Equal("automatic.bin", original.FileName);
        Assert.False(original.FileNameIsOverride);
        Assert.Equal((original.ProfileId, original.DeliveryKind, original.SourceRange, original.SuggestedFileName),
            (edited.ProfileId, edited.DeliveryKind, edited.SourceRange, edited.SuggestedFileName));
        Assert.Equal("customer.bin", edited.FileName);
        Assert.True(edited.FileNameIsOverride);
        Assert.False(edited.WithFileName(original.SuggestedFileName).FileNameIsOverride);
    }

    /// <summary>Effective names remain plain components, never a new destination or source authority.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("../escape.bin")]
    [InlineData("folder/output.bin")]
    [InlineData("C:\\output.bin")]
    public void AdditionalNameOverrideRejectsPathSyntax(string name)
    {
        CompositionAdditionalDeliveryPlan original = new("profile", "delivery", new ByteRange(0, 4), "automatic.bin");
        _ = Assert.Throws<ArgumentException>(() => original.WithFileName(name));
        Assert.Equal("automatic.bin", original.FileName);
    }

    /// <summary>The run request's plain-name check preserves tabs in caller-selected overrides. V0 pins today's result; the owner decides the union in V1.</summary>
    [Fact]
    public void AdditionalNameOverrideRetainsEmbeddedTab()
    {
        CompositionAdditionalDeliveryPlan original = new("profile", "delivery", new ByteRange(0, 4), "automatic.bin");

        // V0 pins current behavior; owner decides the union in V1.
        Assert.Equal("customer\t1.bin", original.WithFileName("customer\t1.bin").FileName);
    }

    /// <summary>One bundle selects only a compiled delivery retained by its exact preparation.</summary>
    [Fact]
    public void AdditionalDeliverySelectionUsesExactPreparedPlan()
    {
        CompositionAdditionalDeliveryPlan prepared = new(
            "profile",
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            new ByteRange(0, 4),
            "a-flashcode.bin");

        Assert.Same(
            prepared,
            CompositionAdditionalDeliveryPlanner.ResolveAdditionalDelivery(
                [prepared],
                CompiledAdditionalDelivery.AbAFlashCodeKind));
        Assert.Null(CompositionAdditionalDeliveryPlanner.ResolveAdditionalDelivery(
            [prepared],
            additionalDeliveryKind: null));
        _ = Assert.Throws<ArgumentException>(() =>
            CompositionAdditionalDeliveryPlanner.ResolveAdditionalDelivery(
                [prepared],
                "not-declared"));
    }

    /// <summary>Bundle receipt must prove exact A-only role, kind, bytes, and accepted-source provenance.</summary>
    [Fact]
    public void ReceiptValidationAcceptsExactAdditionalDeliveryManifest()
    {
        byte[] output = [9, 8, 7, 6];
        byte[] sourceBytes = [1, 2];
        CompositionExecutionBundleSource source = new(
            "dp",
            "dp-slot",
            "source-id",
            FileStamp.FromBytes(sourceBytes),
            "input.bin",
            sourceBytes);
        CompositionAdditionalDeliveryPlan additional = new(
            "profile",
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            new ByteRange(0, 2),
            "a.bin");
        CompositionOutputBundleCommitReceipt receipt = new(
            "C:/delivery/bundle",
            [
                Artifact("output", null, "output.bin", output),
                Artifact(
                    "additional-delivery",
                    CompiledAdditionalDelivery.AbAFlashCodeKind,
                    "a_1.bin",
                    output.AsSpan(0, 2)),
                Artifact("source", "dp", "input_1.bin", sourceBytes),
            ]);

        List<CompositionDeliveryArtifact> delivered = [];
        List<DeliveryArtifactSummary> summaries = [];
        string outputHash = TestSha256.Compute(output);
        string additionalHash = TestSha256.Compute(output.AsSpan(0, 2));
        CompositionOutputBundleCommitReceipt? actual = CompositionRunService.ValidateCommitReceipt(
            new CompositionOutputCommitReceipt("primary", "output.bin", output.Length, outputHash, receipt),
            new OutputArtifactSummary("output.bin", output.Length, outputHash, committed: true),
            [Prepared(additional, output.AsMemory(0, 2))], [source], delivered, summaries);

        Assert.Same(receipt, actual);
        Assert.Equal(
            ["output", "additional-delivery", "source"],
            actual!.Artifacts.Select(static artifact => artifact.Role));
        Assert.Equal(
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            actual.Artifacts[1].BindingId);
        Assert.Equal(2, actual.Artifacts[1].Size);
        Assert.Equal(additionalHash, actual.Artifacts[1].Sha256);
        Assert.Equal<CompositionDeliveryArtifact>(
            [
                new CompositionDeliveryArtifact("additional-delivery", additional.DeliveryKind,
                    Path.Combine(receipt.ResolvedDirectory, "a_1.bin"), "a_1.bin", additionalHash),
                new CompositionDeliveryArtifact("source", "dp", Path.Combine(receipt.ResolvedDirectory, "input_1.bin"),
                    "input_1.bin", TestSha256.Compute(sourceBytes)),
            ],
            delivered);
        DeliveryArtifactSummary summary = Assert.Single(summaries);
        Assert.Equal((additional.DeliveryKind, "a_1.bin", 2L, additionalHash, true, additional.SourceRange),
            (summary.DeliveryKind, summary.FileName, summary.Size, summary.Sha256, summary.Committed, summary.SourceRange));
    }

    /// <summary>A receipt that relabels A-only bytes as a source fails closed.</summary>
    [Fact]
    public void ReceiptValidationRejectsAdditionalDeliveryRoleDrift()
    {
        byte[] output = [9, 8];
        CompositionAdditionalDeliveryPlan additional = new(
            "profile",
            CompiledAdditionalDelivery.AbAFlashCodeKind,
            new ByteRange(0, 1),
            "a.bin");
        CompositionOutputBundleCommitReceipt receipt = new(
            "C:/delivery/bundle",
            [
                Artifact("output", null, "output.bin", output),
                Artifact("source", additional.DeliveryKind, "a.bin", output.AsSpan(0, 1)),
            ]);

        string outputHash = TestSha256.Compute(output);
        _ = Assert.Throws<InvalidOperationException>(() =>
            CompositionRunService.ValidateCommitReceipt(
                new CompositionOutputCommitReceipt("primary", "output.bin", output.Length, outputHash, receipt),
                new OutputArtifactSummary("output.bin", output.Length, outputHash, committed: true),
                [Prepared(additional, output.AsMemory(0, 1))], [], [], []));
    }

    private static PreparedOutput Prepared(CompositionAdditionalDeliveryPlan delivery, ReadOnlyMemory<byte> bytes)
    {
        return CompositionOutputSet.FromDelivery(delivery, delivery.FileName) with { Bytes = bytes };
    }

    private static CompositionOutputBundleArtifactReceipt Artifact(
        string role,
        string? bindingId,
        string fileName,
        ReadOnlySpan<byte> bytes)
    {
        return new CompositionOutputBundleArtifactReceipt(
            role,
            bindingId,
            fileName,
            bytes.Length,
            TestSha256.Compute(bytes));
    }

    /// <summary>Retained delivery bytes are snapshotted with exact path-free manifest facts.</summary>
    [Fact]
    public void SourceSnapshotsAcceptedBytesAndPublishesPathFreeFacts()
    {
        byte[] accepted = [1, 2, 3];
        FileStamp stamp = FileStamp.FromBytes(accepted);

        CompositionExecutionBundleSource source = new(
            "dp",
            "dp-slot",
            "opaque-canonical-identity",
            stamp,
            "dp.bin",
            accepted);
        accepted[0] = 0xFF;

        Assert.Equal("dp", source.Summary.BindingId);
        Assert.Equal("dp-slot", source.Summary.SlotId);
        Assert.Equal("dp.bin", source.Summary.OriginalFileName);
        Assert.Equal(stamp.AcceptedLength, source.Summary.Size);
        Assert.Equal(stamp.Sha256, source.Summary.Sha256);
        Assert.Equal([1, 2, 3], source.Bytes.ToArray());
        Assert.Equal("opaque-canonical-identity", source.AcceptedIdentity);
    }

    /// <summary>Canonical identity policy owns case rules, dedupe order, and virtual exclusion.</summary>
    [Fact]
    public void PlannerDeduplicatesSameIdentityAndStampInBindingOrder()
    {
        byte[] accepted = [1, 2, 3];
        FileStamp stamp = FileStamp.FromBytes(accepted);
        InputArtifactBinding[] candidates =
        [
            Capture("dp", "dp-slot", "C:/input/same.bin", stamp, accepted),
            Capture("dp-alias", "alias-slot", "c:/INPUT/SAME.bin", stamp, accepted),
        ];

        IReadOnlyList<CompositionExecutionBundleSource> actual =
            CompositionOutputBundleSourcePlanner.Canonicalize(
                candidates,
                new CaseInsensitiveIdentityPolicy());

        CompositionExecutionBundleSource source = Assert.Single(actual);
        Assert.Equal("dp", source.Summary.BindingId);
        Assert.Equal("same.bin", source.Summary.OriginalFileName);
    }

    /// <summary>The same canonical identity with a different accepted stamp fails closed.</summary>
    [Fact]
    public void PlannerRejectsSameIdentityWithDifferentStamp()
    {
        byte[] first = [1];
        byte[] second = [2];
        InputArtifactBinding[] candidates =
        [
            Capture("dp", "dp-slot", "C:/input/same.bin", FileStamp.FromBytes(first), first),
            Capture("tp", "tp-slot", "c:/INPUT/SAME.bin", FileStamp.FromBytes(second), second),
        ];

        _ = Assert.Throws<InvalidOperationException>(() =>
            CompositionOutputBundleSourcePlanner.Canonicalize(
                candidates,
                new CaseInsensitiveIdentityPolicy()));
    }

    /// <summary>General Merge proposals retain distinct captures and deduplicate repeated identical captures.</summary>
    [Fact]
    public void PlannerPreservesConflictingCaptureIdentitiesInBindingOrder()
    {
        byte[] first = [1, 2];
        byte[] second = [1, 3];
        FileStamp firstStamp = FileStamp.FromBytes(first);
        FileStamp secondStamp = FileStamp.FromBytes(second);
        InputArtifactBinding[] candidates =
        [
            Capture("first", "first-slot", "same.bin", firstStamp, first),
            Capture("second", "second-slot", "same.bin", secondStamp, second),
            Capture("second-again", "second-slot", "same.bin", secondStamp, second),
            Capture("first-again", "first-slot", "same.bin", firstStamp, first),
        ];

        IReadOnlyList<CompositionExecutionBundleSource> actual = CompositionOutputBundleSourcePlanner.Canonicalize(
            candidates, new CaseInsensitiveIdentityPolicy(), preserveConflictingCaptures: true);

        Assert.Equal([("first", "first-slot", "SAME.BIN", firstStamp), ("second", "second-slot", "SAME.BIN", secondStamp)],
            actual.Select(static source => (source.Summary.BindingId, source.Summary.SlotId, source.AcceptedIdentity, source.FileStamp)));
        Assert.Equal(first, actual[0].Bytes.ToArray());
        Assert.Equal(second, actual[1].Bytes.ToArray());
    }

    /// <summary>Retaining conflicts never permits a capture whose bytes disagree with its own stamp.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlannerRejectsBytesThatDoNotMatchTheirAcceptedStamp(bool preserveConflictingCaptures)
    {
        InputArtifactBinding candidate = Capture("input", "slot", "source.bin", FileStamp.FromBytes([1, 2]), [1, 3]);

        _ = Assert.Throws<InvalidOperationException>(() => CompositionOutputBundleSourcePlanner.Canonicalize(
            [candidate], new CaseInsensitiveIdentityPolicy(), preserveConflictingCaptures));
    }

    private static InputArtifactBinding Capture(string id, string slotId, string path, FileStamp stamp, byte[] bytes)
    {
        return new InputArtifactBinding(id, id, path, acceptedContentStamp: stamp)
        {
            CompiledSlotId = slotId,
            Capture = new SelectedFileContentInspection([.. bytes]),
        };
    }

    private sealed class CaseInsensitiveIdentityPolicy : ICompositionArtifactIdentityPolicy
    {
        public CompositionAcceptedArtifactIdentity Resolve(string artifactLocator)
        {
            string normalized = artifactLocator.Replace('\\', '/').ToUpperInvariant();
            string originalFileName = artifactLocator[(artifactLocator.LastIndexOf('/') + 1)..];
            return new CompositionAcceptedArtifactIdentity(normalized, originalFileName);
        }
    }
}
