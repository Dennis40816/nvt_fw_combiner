using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.TestSupport;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies General preparation cannot overwrite a newer accepted session.</summary>
public sealed partial class GeneralPreparationFreshnessTests
{
    private static GeneralMergeDraftState Draft(long target)
    {
        return new(new GeneralMergeOutputInitializer(16, 0xA5), new GeneralMappingDraftState(
        [
            new GeneralMappingDraftRow(MappingId, ExplicitMappingOperationKind.CopyRange,
                GeneralMappingSource.File(SourcePath), new ByteRange(0, SourceBytes.Length),
                CompositionAddressSpaceIds.OutputImage, new ByteRange(target, SourceBytes.Length),
                OverlapPolicy.Reject, 1, "Synthetic General merge."),
        ]));
    }

    private static GeneralAuthoringExperience Experience(Planner planner, Inspector inspector)
    {
        return new(planner, inspector, new UnusedRuntimeLeases(), new FakeClock([DateTimeOffset.UnixEpoch]));
    }

    private sealed class InlineProgress(Action<AuthoringInspectionProgress> report) : IProgress<AuthoringInspectionProgress>
    {
        public void Report(AuthoringInspectionProgress value)
        {
            report(value);
        }
    }

    private sealed class ProgressGate(int completedWork, CancellationToken cancellationToken)
        : IProgress<AuthoringInspectionProgress>
    {
        internal TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Report(AuthoringInspectionProgress value)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (value.CompletedWork == completedWork)
            {
                Reached.SetResult();
                Release.Task.GetAwaiter().GetResult();
            }
        }
    }

    private sealed class Inspector(bool failCapture = false) : ISelectedFileContentInspector
    {
        // Test-thread owned fault injection; identity checks never supply execution bytes.
        internal FileStamp? CurrentIdentity { get; set; }
        internal Exception? IdentityFailure { get; set; }
        internal Action? DuringIdentityRead { get; set; }
        internal int IdentityReads { get; private set; }
        internal byte[] CaptureBytes { get; set; } = SourceBytes;
        private int _readCount;
        internal int ReadCount => Volatile.Read(ref _readCount);

        public ValueTask<SelectedFileContentInspection> InspectAsync(string selectedPath, long maximumBytes,
            CancellationToken cancellationToken,
            SelectedFileContentInspectionMode mode = SelectedFileContentInspectionMode.CaptureBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (mode == SelectedFileContentInspectionMode.IdentityOnly)
            {
                IdentityReads++;
                DuringIdentityRead?.Invoke();
                return IdentityFailure is { } failure
                    ? throw failure
                    : ValueTask.FromResult(new SelectedFileContentInspection(
                        CurrentIdentity ?? FileStamp.FromBytes(SourceBytes)));
            }
            Assert.Equal(SelectedFileContentInspectionMode.CaptureBytes, mode);
            _ = Interlocked.Increment(ref _readCount);
            return failCapture
                ? throw new IOException("Synthetic capture failure.")
                : ValueTask.FromResult(new SelectedFileContentInspection(FileStamp.FromBytes(CaptureBytes),
                    acceptedBytes: CaptureBytes));
        }
    }

    private sealed class ResourceGate : IReadOnlyList<GeneralInputResource>
    {
        internal TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Count => 1;
        public GeneralInputResource this[int index] => new(MappingId, SourceBytes.Length);

        public IEnumerator<GeneralInputResource> GetEnumerator()
        {
            Reached.SetResult();
            Release.Task.GetAwaiter().GetResult();
            yield return this[0];
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private sealed class Planner(ResourceGate? resources = null, bool mismatchMapping = false,
        bool mismatchLength = false, bool authoringAvailable = true, bool disregardRetainedCapability = false)
        : IGeneralAuthoringPlanner
    {
        internal GeneralMergeAuthoringPlan? LastPlan { get; private set; }

        public GeneralMergeAuthoringPlanResult PlanGeneralMerge(string icId, GeneralMergeDraftState draft,
            IReadOnlyDictionary<string, long> observedFileLengths, ResolvedCapability? retainedCapability)
        {
            GeneralMappingDraftRow row = Assert.Single(draft.Mappings.Rows);
            GeneralAuthoringAdmissionResult admission = new(draft.Mappings, "synthetic-parent", null,
                new GeneralResourceLimits(1, 16, 16, 16), [new GeneralInputResource(MappingId, observedFileLengths[MappingId])],
                [new GeneralOccupancySegment(MappingId, row.Source.Kind, row.TargetAddressSpaceId, row.TargetRange)], []);
            ResolvedCapability capability = retainedCapability is null
                ? Capability(draft, admission, authoringAvailable)
                : disregardRetainedCapability
                    ? retainedCapability.BindGeneralExecutionPlan(retainedCapability.GeneralExecutionPlan!)
                    : retainedCapability;
            GeneralMappingDraftState mappingDraft = mismatchMapping ? Draft(row.TargetRange.Start + 1).Mappings : draft.Mappings;
            IReadOnlyList<GeneralInputResource> inputs = mismatchLength
                ? [new GeneralInputResource(MappingId, SourceBytes.Length + 1)]
                : resources ?? admission.InputResources;
            GeneralMergeAuthoringPlan plan = new(mappingDraft, capability, inputs);
            LastPlan = plan;
            return new(plan, capability.GeneralExecutionPlan!.Admission, []);
        }

        private static ResolvedCapability Capability(GeneralMergeDraftState draft, GeneralAuthoringAdmissionResult admission,
            bool authoringAvailable)
        {
            CapabilityRouteIdentity identity = new(IcId, ExperienceIds.GeneralMerge, "none", "general-test-map");
            GeneralMappingDraftRow row = Assert.Single(draft.Mappings.Rows);
            CompositionPlan plan = new(ImageInitialization.Blank(CompositionAddressSpaceIds.OutputImage, 16, 0xA5),
                [new AddressSpace(MappingId, SourceBytes.Length, AddressSpaceMutability.Immutable),
                 new AddressSpace(CompositionAddressSpaceIds.OutputImage, 16, AddressSpaceMutability.Mutable)],
                [CompositionOperation.CopyRange(MappingId, 100, MappingId, row.SourceRange, row.TargetAddressSpaceId,
                    row.TargetRange, OverlapPolicy.Reject, row.Reason)]);
            CompiledComposition compiled = CompiledCompositionTestFactory.Create(plan,
                new TestCompiledCompositionIdentity("synthetic-general", "1.0.0", IcId, ExperienceIds.GeneralMerge,
                    ExperienceIds.GeneralMerge, CompositionKind.Merge), "general.bin", mapId: identity.MapVariant,
                nonReferenceArtifactClass: CompiledInputArtifactClass.Auxiliary);
            string fingerprint = new('a', 64);
            ResolutionToken token = new("synthetic-general-publication");
            return new ResolvedCapability(identity, fingerprint, compiled,
                Decision(authoringAvailable ? CapabilityAuthoringAvailability.Available : CapabilityAuthoringAvailability.Unavailable),
                Decision(CapabilityPublicationStatus.TestOnly),
                Decision(CapabilityEvidenceStatus.SyntheticOracle), MetadataPlanDefinition.Empty.Resolve(token), token)
                .BindGeneralExecutionPlan(new AcceptedGeneralExecutionPlan(admission,
                    [new InputArtifactBinding(MappingId, MappingId, SourcePath)]));

            PinnedCapabilityDecision<T> Decision<T>(T value) where T : struct, Enum
            {
                return new(typeof(T).Name, identity.RouteId, fingerprint, value, "synthetic-general");
            }
        }

        public bool CanPlanGeneralReplace(string icId)
        {
            return false;
        }

        public GeneralAuthoringAdmissionResult GetGeneralMergeAdmission(string icId, GeneralMergeDraftState draft)
        {
            throw new NotSupportedException();
        }

        public GeneralAuthoringAdmissionResult? GetGeneralReplaceAdmission(string icId, long referenceCapacity,
            GeneralMappingDraftState mappingDraft)
        {
            throw new NotSupportedException();
        }

        public GeneralMergeOutputInitializer GetGeneralMergeDefaultOutputInitializer(string icId)
        {
            throw new NotSupportedException();
        }

        public GeneralReplaceAuthoringPlanResult PlanGeneralReplace(string icId, string number, GeneralMappingDraftState draft,
            ReadOnlyMemory<byte> referenceBytes, IReadOnlyDictionary<string, long> observedFileLengths,
            ResolvedCapability? retainedCapability)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class UnusedRuntimeLeases : IRuntimeDependencyReadinessLeaseProvider
    {
        public RuntimeDependencyReadinessLease AcquireCurrent()
        {
            throw new NotSupportedException();
        }
    }
}
