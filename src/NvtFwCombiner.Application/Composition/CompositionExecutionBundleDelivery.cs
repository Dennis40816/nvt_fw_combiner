using System.Collections.ObjectModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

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
    internal static IReadOnlyList<CompositionOutputBundleSourceCandidate> CreateCandidates(
        ActiveSessionSnapshot session)
    {
        ArgumentNullException.ThrowIfNull(session);
        ResolvedCapability capability = session.ExactCapability ??
            throw new InvalidOperationException(
                "Bundle source planning requires one exact accepted capability.");
        if (capability.GeneralExecutionPlan is { } plan)
        {
            CompiledComposition compiled = capability.CompiledComposition;
            InputArtifactBinding[] bindings =
                AcceptedSessionExecutionInputs.CreateGeneralBindings(compiled, session, plan.InputBindings);
            List<CompositionOutputBundleSourceCandidate> generalSources = [];
            foreach (InputArtifactBinding binding in bindings)
            {
                InputArtifactBinding planned = plan.InputBindings.Single(input => input.AddressSpaceId == binding.AddressSpaceId);
                byte[] bytes = session.Slots.Single(slot => slot.DefinitionId == planned.BindingId).AcceptedByteArray!;

                generalSources.Add(new CompositionOutputBundleSourceCandidate(
                    binding.AddressSpaceId,
                    compiled.V2Details.InputContract.SpaceBindings.Single(input => input.AddressSpaceId == binding.AddressSpaceId).SlotId,
                    binding.ArtifactId,
                    binding.AcceptedContentStamp!.Value,
                    bytes));
            }

            return generalSources.AsReadOnly();
        }
        Dictionary<string, AuthoringInputSlotStatus> statuses = session.InputSlotStatuses
            .Where(static status => status.AcceptedByteArray is not null)
            .ToDictionary(static status => status.AddressSpaceId, StringComparer.Ordinal);
        List<CompositionOutputBundleSourceCandidate> candidates = [];
        foreach (CompiledInputSpaceBinding binding in capability.CompiledComposition.V2Details
                     .InputContract.SpaceBindings)
        {
            if (!statuses.TryGetValue(
                    binding.AddressSpaceId,
                    out AuthoringInputSlotStatus? status) ||
                status.SelectedPathHint is not { } artifactLocator)
            {
                continue;
            }

            byte[] bytes = status.AcceptedByteArray!;
            FileStamp stamp = status.FileStamp ?? throw new InvalidOperationException(
                $"Bundle source '{binding.AddressSpaceId}' has no accepted content stamp.");
            candidates.Add(new CompositionOutputBundleSourceCandidate(
                binding.AddressSpaceId,
                status.SlotId,
                artifactLocator,
                stamp,
                bytes));
        }

        return candidates.AsReadOnly();
    }

    internal static IReadOnlyList<CompositionExecutionBundleSource> Canonicalize(
        IEnumerable<CompositionOutputBundleSourceCandidate> candidates,
        ICompositionArtifactIdentityPolicy identityPolicy,
        bool preserveConflictingCaptures = false,
        List<CompositionOutputBundleSourceSummary>? logicalSources = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(identityPolicy);
        List<CompositionExecutionBundleSource> sources = [];
        foreach (CompositionOutputBundleSourceCandidate candidate in candidates)
        {
            CompositionAcceptedArtifactIdentity identity =
                identityPolicy.Resolve(candidate.ArtifactLocator);
            CompositionExecutionBundleSource? duplicate = sources.FirstOrDefault(source =>
                StringComparer.Ordinal.Equals(
                    source.AcceptedIdentity,
                    identity.CanonicalIdentity) &&
                (!preserveConflictingCaptures || source.FileStamp == candidate.FileStamp));
            if (duplicate is not null)
            {
                if (duplicate.FileStamp != candidate.FileStamp ||
                    !duplicate.Bytes.Span.SequenceEqual(candidate.Bytes.Span))
                {
                    throw new InvalidOperationException(
                        $"Bundle source identity '{candidate.BindingId}' has conflicting accepted content.");
                }

                logicalSources?.Add(new(candidate.BindingId, candidate.SlotId, identity.OriginalFileName, candidate.FileStamp));
                continue;
            }

            if (candidate.FileStamp != FileStamp.FromBytes(candidate.Bytes.Span))
            {
                throw new InvalidOperationException(
                    $"Bundle source '{candidate.BindingId}' bytes conflict with its accepted stamp.");
            }

            CompositionExecutionBundleSource accepted = new(
                candidate.BindingId,
                candidate.SlotId,
                identity.CanonicalIdentity,
                candidate.FileStamp,
                identity.OriginalFileName,
                candidate.Bytes.Span);
            sources.Add(accepted);
            logicalSources?.Add(accepted.Summary);
        }

        return new ReadOnlyCollection<CompositionExecutionBundleSource>(sources);
    }
}

/// <summary>Path-bearing internal source input consumed only by the platform identity seam.</summary>
internal sealed class CompositionOutputBundleSourceCandidate
{
    internal CompositionOutputBundleSourceCandidate(
        string bindingId,
        string slotId,
        string artifactLocator,
        FileStamp fileStamp,
        ReadOnlySpan<byte> bytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingId);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactLocator);
        BindingId = bindingId;
        SlotId = slotId;
        ArtifactLocator = artifactLocator;
        FileStamp = fileStamp;
        Bytes = bytes.ToArray();
    }

    internal string BindingId { get; }

    internal string SlotId { get; }

    internal string ArtifactLocator { get; }

    internal FileStamp FileStamp { get; }

    internal ReadOnlyMemory<byte> Bytes { get; }
}
