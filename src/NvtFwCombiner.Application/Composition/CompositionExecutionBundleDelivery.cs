using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;

#pragma warning disable CS1591 // Infrastructure adapter contracts are not end-user API.

namespace NvtFwCombiner.Application.Composition;

/// <summary>Path-free exact accepted source shown before bundle delivery.</summary>
public sealed class CompositionOutputBundleSourceSummary
{
    internal CompositionOutputBundleSourceSummary(
        string bindingId,
        string slotId,
        string originalFileName,
        FileStamp fileStamp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        BindingId = bindingId;
        SlotId = slotId;
        OriginalFileName = originalFileName;
        Size = fileStamp.AcceptedLength;
        Sha256 = fileStamp.Sha256;
    }

    /// <summary>Canonical compiled input binding.</summary>
    public string BindingId { get; }

    /// <summary>Canonical compiled slot.</summary>
    public string SlotId { get; }

    /// <summary>Safe original plain filename.</summary>
    public string OriginalFileName { get; }

    /// <summary>Accepted complete source size.</summary>
    public long Size { get; }

    /// <summary>Accepted complete source SHA-256.</summary>
    public string Sha256 { get; }
}

/// <summary>One immutable accepted source retained privately for atomic delivery.</summary>
public sealed class CompositionExecutionBundleSource
{
    internal CompositionExecutionBundleSource(
        string bindingId,
        string slotId,
        string acceptedIdentity,
        FileStamp fileStamp,
        string originalFileName,
        ReadOnlySpan<byte> bytes)
    {
        Summary = new CompositionOutputBundleSourceSummary(
            bindingId,
            slotId,
            originalFileName,
            fileStamp);
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptedIdentity);
        AcceptedIdentity = acceptedIdentity;
        FileStamp = fileStamp;
        Bytes = bytes.ToArray();
    }

    public CompositionOutputBundleSourceSummary Summary { get; }

    public string AcceptedIdentity { get; }

    public FileStamp FileStamp { get; }

    public ReadOnlyMemory<byte> Bytes { get; }
}

/// <summary>Exact accepted-session, naming, and source admission retained by one proposal.</summary>
internal sealed class CompositionOutputBundleAdmission
{
    internal CompositionOutputBundleAdmission(
        ActiveSessionSnapshot session,
        CompositionOutputPreparation outputPreparation,
        IReadOnlyList<CompositionExecutionBundleSource> sources)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(outputPreparation);
        ArgumentNullException.ThrowIfNull(sources);
        AcceptedCapability = session.ExactCapability ?? throw new InvalidOperationException(
            "Bundle preparation requires one exact accepted capability.");
        WorkflowId = session.WorkflowId;
        PublicationIdentity = session.PublicationIdentity;
        if (PublicationIdentity.CompilationFingerprint is null)
        {
            throw new InvalidOperationException(
                "Bundle preparation requires one exact compilation fingerprint.");
        }
        if (AcceptedCapability.CompiledComposition.CompilationFingerprint != PublicationIdentity.CompilationFingerprint)
        {
            throw new InvalidOperationException(
                "Bundle preparation compilation does not match its accepted capability.");
        }

        ValidateCanonicalOutput(outputPreparation.OutputName);
        OutputPreparation = outputPreparation;
        Sources = Array.AsReadOnly([.. sources]);
    }

    internal ResolvedCapability AcceptedCapability { get; }

    internal string WorkflowId { get; }

    private CapabilityPublicationIdentity PublicationIdentity { get; }

    internal CompositionOutputPreparation OutputPreparation { get; }

    internal IReadOnlyList<CompositionExecutionBundleSource> Sources { get; }

    internal OutputNameResolution PreparedOutputName => new(
        OutputPreparation.OutputName.FileName,
        OutputPreparation.OutputName.OutputNaming,
        OutputPreparation.OutputName.Issues,
        OutputPreparation.OutputName.IssueCauses);

    internal void ValidateSession(ActiveSessionSnapshot session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.WorkflowId != WorkflowId || session.PublicationIdentity != PublicationIdentity ||
            !ReferenceEquals(session.ExactCapability, AcceptedCapability) || !session.ExecutionAdmitted)
        {
            throw new InvalidOperationException(
                "Bundle admission does not match the exact accepted session publication.");
        }
    }

    private static void ValidateCanonicalOutput(CompositionOutputNamePreview output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanUseAutomaticName ||
            output.OutputNaming is { IsExplicitOverride: true } ||
            (output.OutputNaming is { } naming && !StringComparer.Ordinal.Equals(
                output.FileName,
                naming.AutomaticFileName)))
        {
            throw new InvalidOperationException(
                "Bundle preparation requires one canonical automatic output name.");
        }
    }
}

/// <summary>Application-owned canonical source planner for prepared bundle delivery.</summary>
internal static class CompositionOutputBundleSourcePlanner
{
    internal static IReadOnlyList<CompositionExecutionBundleSource> Canonicalize(
        IEnumerable<InputArtifactBinding> bindings,
        ICompositionArtifactIdentityPolicy identityPolicy,
        bool preserveConflictingCaptures = false)
    {
        List<CompositionExecutionBundleSource> sources = [];
        foreach (InputArtifactBinding binding in bindings)
        {
            CompositionAcceptedArtifactIdentity identity = identityPolicy.Resolve(binding.ArtifactId);
            FileStamp stamp = binding.AcceptedContentStamp!.Value;
            if (stamp != binding.CapturedStamp)
            {
                throw new InvalidOperationException(
                    $"Bundle source '{binding.BindingId}' bytes conflict with its accepted stamp.");
            }

            CompositionExecutionBundleSource? duplicate = sources.FirstOrDefault(source =>
                source.AcceptedIdentity == identity.CanonicalIdentity &&
                (!preserveConflictingCaptures || source.FileStamp == stamp));
            if (duplicate is not null)
            {
                if (duplicate.FileStamp != stamp || !duplicate.Bytes.Span.SequenceEqual(binding.AcceptedBytes))
                {
                    throw new InvalidOperationException(
                        $"Bundle source identity '{binding.BindingId}' has conflicting accepted content.");
                }

                continue;
            }

            sources.Add(new CompositionExecutionBundleSource(
                binding.AddressSpaceId, binding.BundleSlotId, identity.CanonicalIdentity,
                stamp, identity.OriginalFileName, binding.AcceptedBytes));
        }

        return sources.AsReadOnly();
    }
}
