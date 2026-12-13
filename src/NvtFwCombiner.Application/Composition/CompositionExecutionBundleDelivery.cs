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
        SelectedRouteId = session.SelectedRouteId;
        ResolutionToken = session.ResolutionToken;
        AuthoringRevision = session.AuthoringRevision;
        CapabilityFingerprint = session.CapabilityFingerprint;
        CompilationFingerprint = session.CompilationFingerprint ??
            throw new InvalidOperationException(
                "Bundle preparation requires one exact compilation fingerprint.");
        if (!StringComparer.Ordinal.Equals(
                AcceptedCapability.CompiledComposition.CompilationFingerprint,
                CompilationFingerprint))
        {
            throw new InvalidOperationException(
                "Bundle preparation compilation does not match its accepted capability.");
        }

        ValidateCanonicalOutput(outputPreparation.OutputName);
        OutputPreparation = outputPreparation;
        Sources = Array.AsReadOnly([.. sources]);
        PublicationIdentity = new CompositionOutputBundleAdmissionIdentity(
            WorkflowId,
            SelectedRouteId,
            ResolutionToken,
            AuthoringRevision,
            CapabilityFingerprint,
            CompilationFingerprint);
    }

    internal ResolvedCapability AcceptedCapability { get; }

    internal string WorkflowId { get; }

    internal string SelectedRouteId { get; }

    internal ResolutionToken ResolutionToken { get; }

    internal AuthoringRevision AuthoringRevision { get; }

    internal string CapabilityFingerprint { get; }

    internal string CompilationFingerprint { get; }

    internal CompositionOutputPreparation OutputPreparation { get; }

    internal IReadOnlyList<CompositionExecutionBundleSource> Sources { get; }

    internal CompositionOutputBundleAdmissionIdentity PublicationIdentity { get; }

    internal OutputNameResolution PreparedOutputName => new(
        OutputPreparation.OutputName.FileName,
        OutputPreparation.OutputName.OutputNaming,
        OutputPreparation.OutputName.Issues,
        OutputPreparation.OutputName.IssueCauses);

    internal void ValidateSession(ActiveSessionSnapshot session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!PublicationIdentity.Matches(
                session.WorkflowId,
                session.SelectedRouteId,
                session.ResolutionToken,
                session.AuthoringRevision,
                session.CapabilityFingerprint,
                session.CompilationFingerprint,
                ReferenceEquals(session.ExactCapability, AcceptedCapability),
                session.ExecutionAdmitted))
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

/// <summary>Exact accepted publication coordinates retained independently of host paths.</summary>
internal sealed record CompositionOutputBundleAdmissionIdentity(
    string WorkflowId,
    string SelectedRouteId,
    ResolutionToken ResolutionToken,
    AuthoringRevision AuthoringRevision,
    string CapabilityFingerprint,
    string CompilationFingerprint)
{
    internal bool Matches(
        string workflowId,
        string selectedRouteId,
        ResolutionToken resolutionToken,
        AuthoringRevision authoringRevision,
        string capabilityFingerprint,
        string? compilationFingerprint,
        bool exactCapabilityMatches,
        bool executionAdmitted)
    {
        return StringComparer.Ordinal.Equals(workflowId, WorkflowId) &&
            StringComparer.Ordinal.Equals(selectedRouteId, SelectedRouteId) &&
            resolutionToken == ResolutionToken &&
            authoringRevision == AuthoringRevision &&
            StringComparer.Ordinal.Equals(capabilityFingerprint, CapabilityFingerprint) &&
            StringComparer.Ordinal.Equals(compilationFingerprint, CompilationFingerprint) &&
            exactCapabilityMatches &&
            executionAdmitted;
    }
}

/// <summary>Application-owned canonical source planner for prepared bundle delivery.</summary>
internal static class CompositionOutputBundleSourcePlanner
{
    internal static IReadOnlyList<CompositionExecutionBundleSource> Create(
        ActiveSessionSnapshot session,
        ICompositionArtifactIdentityPolicy identityPolicy)
    {
        // Distinct General Merge captures stay visible; run admission owns the typed conflict refusal.
        return Canonicalize(CreateCandidates(session), identityPolicy,
            preserveConflictingCaptures: session.WorkflowId == ExperienceIds.GeneralMerge);
    }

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
            (InputArtifactBinding[] bindings, IReadOnlyDictionary<string, byte[]> artifacts) =
                session.WorkflowId == ExperienceIds.GeneralReplace
                    ? AcceptedSessionExecutionInputs.CreateGeneralReplaceBindings(compiled, session,
                        plan.InputBindings, plan.VirtualArtifacts,
                        AcceptedSessionExecutionInputs.ResolveReferenceImageAddressSpaceId(compiled))
                    : AcceptedSessionExecutionInputs.CreateGeneralBindings(compiled, session,
                        plan.InputBindings, plan.VirtualArtifacts);
            return Array.AsReadOnly(bindings.Select(binding =>
            {
                byte[] bytes = artifacts[binding.ArtifactId];
                if (session.WorkflowId == ExperienceIds.GeneralMerge && binding.AcceptedContentStamp is not null)
                {
                    InputArtifactBinding planned = plan.InputBindings.Single(input => input.AddressSpaceId == binding.AddressSpaceId);
                    bytes = session.Slots.Single(slot => slot.DefinitionId == planned.BindingId).AcceptedByteArray!;
                }

                return new CompositionOutputBundleSourceCandidate(
                    binding.AddressSpaceId,
                    compiled.V2Details.InputContract.SpaceBindings.Single(input => input.AddressSpaceId == binding.AddressSpaceId).SlotId,
                    binding.ArtifactId,
                    binding.AcceptedContentStamp ?? FileStamp.FromBytes(bytes),
                    bytes);
            }).ToArray());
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
            if (stamp != FileStamp.FromBytes(bytes))
            {
                throw new InvalidOperationException(
                    $"Bundle source '{binding.AddressSpaceId}' bytes conflict with its accepted stamp.");
            }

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
        bool preserveConflictingCaptures = false)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(identityPolicy);
        List<CompositionExecutionBundleSource> sources = [];
        foreach (CompositionOutputBundleSourceCandidate candidate in candidates)
        {
            if (VirtualArtifactLocator.IsVirtual(candidate.ArtifactLocator))
            {
                continue;
            }

            if (candidate.FileStamp != FileStamp.FromBytes(candidate.Bytes.Span))
            {
                throw new InvalidOperationException(
                    $"Bundle source '{candidate.BindingId}' bytes conflict with its accepted stamp.");
            }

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

                continue;
            }

            sources.Add(new CompositionExecutionBundleSource(
                candidate.BindingId,
                candidate.SlotId,
                identity.CanonicalIdentity,
                candidate.FileStamp,
                identity.OriginalFileName,
                candidate.Bytes.Span));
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

/// <summary>Application-owned delivery projection consumed directly from one prepared admission.</summary>
public sealed class CompositionExecutionBundleDelivery
{
    internal CompositionExecutionBundleDelivery(CompositionOutputBundleIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ParentDirectory = intent.ParentDirectory;
        FolderName = intent.FolderName;
        Admission = intent.Admission;
        PreparedOutputName = intent.PreparedOutputName;
        OutputFileNameIsOverride = intent.OutputFileNameIsOverride;
        Sources = intent.Admission.Sources;
        AdditionalDelivery = intent.AdditionalDelivery;
    }

    public string ParentDirectory { get; }

    public string FolderName { get; }

    internal CompositionOutputBundleAdmission Admission { get; }

    internal OutputNameResolution PreparedOutputName { get; }

    internal bool OutputFileNameIsOverride { get; }

    public IReadOnlyList<CompositionExecutionBundleSource> Sources { get; }

    public CompositionAdditionalDeliveryPlan? AdditionalDelivery { get; }

    /// <summary>Returns the requested prepared delivery, or null when no delivery was requested.</summary>
    /// <exception cref="ArgumentException">The requested kind is blank or undeclared.</exception>
    public static CompositionAdditionalDeliveryPlan? ResolveAdditionalDelivery(
        IReadOnlyList<CompositionAdditionalDeliveryPlan> preparedDeliveries,
        string? additionalDeliveryKind)
    {
        ArgumentNullException.ThrowIfNull(preparedDeliveries);
        if (additionalDeliveryKind is null)
        {
            return null;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(additionalDeliveryKind);
        return preparedDeliveries.SingleOrDefault(delivery => StringComparer.Ordinal.Equals(
                delivery.DeliveryKind,
                additionalDeliveryKind)) ??
            throw new ArgumentException(
                $"Bundle additional delivery '{additionalDeliveryKind}' is not declared by the exact prepared output.",
                nameof(additionalDeliveryKind));
    }
}
