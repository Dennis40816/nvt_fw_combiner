// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

public sealed partial class AuthoringSessionState
{
    /// <summary>Claims the next Customized Merge acceptance and supersedes earlier claims.</summary>
    internal GeneralMergePreparationClaim BeginGeneralMergePreparation()
    {
        lock (_transitionLock)
        {
            object identity = new();
            _generalMergePreparationIdentity = identity;
            return new GeneralMergePreparationClaim(identity, _current, CurrentAuthoringRevision.Next());
        }
    }

    /// <summary>
    /// Accepts one complete preparation in a single transition, only while its claimed live snapshot is
    /// current. A refused row leaves the session unchanged.
    /// </summary>
    internal AuthoringSessionTransitionResult TryAcceptGeneralMerge(
        GeneralMergePreparationClaim claim,
        AuthoringCapabilityCatalogSnapshot catalog,
        GeneralMergeDraftState draft,
        IReadOnlyDictionary<string, GeneralSelectedFileInspection> inspections)
    {
        RequireOwnCatalog(catalog);
        lock (_transitionLock)
        {
            // A newer request can begin without changing the live snapshot;
            // another session transition can change the snapshot without beginning a request.
            if (!ReferenceEquals(_generalMergePreparationIdentity, claim.Identity) ||
                !ReferenceEquals(_current, claim.Snapshot))
            {
                return Failure(
                    AuthoringSessionIssueCodes.StalePublication,
                    "The Customized Merge preparation no longer owns the current authoring session.",
                    WorkflowId);
            }

            AuthoringCapabilityRoute route = catalog.Routes.Single();
            if (KeepUnchangedSelection(catalog, route) is { Succeeded: false } refused)
            {
                return refused;
            }

            List<GeneralMappingDraftRow> acceptedRows = [];
            List<InputArtifactBinding> bindings = [];
            Dictionary<string, AuthoringSlotState> slots = new(StringComparer.Ordinal);
            foreach (GeneralMappingDraftRow row in draft.Mappings.Rows)
            {
                AuthoringSlotDefinitionReference? definition = route.SlotDefinitions.SingleOrDefault(slot =>
                    StringComparer.Ordinal.Equals(slot.DefinitionId, row.MappingId));
                if (definition is null ||
                    !inspections.TryGetValue(row.MappingId, out GeneralSelectedFileInspection? inspection) ||
                    !StringComparer.Ordinal.Equals(row.SourceReference, inspection.SelectedPathHint) ||
                    (definition.ExpectedLength is { } expectedLength &&
                        inspection.FileStamp.AcceptedLength != expectedLength))
                {
                    return Failure(
                        AuthoringSessionIssueCodes.StaleInspection,
                        "The selected-file inspection does not match the Customized Merge input.",
                        row.MappingId);
                }

                acceptedRows.Add(row.WithAcceptedFileStamp(inspection.FileStamp));
                AuthoringSlotState acceptedSlot = new(
                    row.MappingId,
                    inspection.SelectedPathHint,
                    inspection.FileStamp,
                    AuthoringSlotLifecycle.Verified,
                    acceptedBytes: inspection.AcceptedByteArray);
                slots.Add(row.MappingId, acceptedSlot);
                if (route.ExactCapability is { GeneralExecutionPlan: { } plan } capability)
                {
                    // A retained compilation keeps row order and address spaces, but its paths can be stale.
                    InputArtifactBinding planned = plan.InputBindings[bindings.Count];
                    bindings.Add(AcceptedSessionExecutionInputs.CreateCompiledBinding(
                        capability.CompiledComposition, planned.AddressSpaceId, row.SourceReference,
                        inspection.FileStamp, selectionId: row.MappingId, acceptedBytes: acceptedSlot.AcceptedByteArray));
                }
            }

            ActiveSessionSnapshot snapshot = CreateSnapshot(
                catalog, route, claim.Revision,
                route.SlotDefinitions.Select(definition => slots[definition.DefinitionId]),
                new GeneralMergeDraftState(draft.OutputInitializer, new GeneralMappingDraftState(acceptedRows)),
                route.CapabilityFingerprint,
                [
                    new AuthoringDerivedPublication(
                        AuthoringDerivedResultKind.Validation,
                        $"{ExperienceIds.GeneralMerge}-readiness:{claim.Revision.Value}",
                        route.CompilationFingerprint),
                ], acceptedInputs: bindings.AsReadOnly());
            _catalog = catalog;
            Volatile.Write(ref _current, snapshot);
            _generalMergePreparationIdentity = null;
            return new AuthoringSessionTransitionResult(snapshot, null);
        }
    }
}

/// <summary>The live snapshot one Customized Merge preparation started from, and the revision it may publish.</summary>
internal sealed record GeneralMergePreparationClaim(
    object Identity,
    ActiveSessionSnapshot? Snapshot,
    AuthoringRevision Revision);
