using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>
/// Refused exact compilations after a length-decided or content-decided prerequisite. A scripted compiler adapter
/// supplies refusals that no published profile produces on demand.
/// </summary>
public sealed class CompiledAuthoringPrerequisiteTests
{
    private const string Ic = "NT-HEADLESS";
    private const string Extra = "extra-input-slot";
    private const string Refused = "synthetic.compilation.refused";

    /// <summary>
    /// Both kinds keep the compiler issue. A length-decided batch also blocks each selected input with it; a
    /// content-decided batch publishes no input status.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefusedBatchCompilationKeepsTheIssue(bool contentDecided)
    {
        ScriptedResolver resolver = new(contentDecided, static _ => Refusal());
        CompiledAuthoringWorkflowService service = new(resolver);

        CompiledAuthoringInspectionBatch batch = service.InspectBatch(
            Ic, new AuthoringRevision(1), [Selected(SourceSlot), Selected(Extra)]);

        Assert.Equal(Refused, Assert.Single(batch.Issues).Code);
        Assert.Null(Assert.Single(batch.Catalog.Routes).ExactCapability);
        Assert.Equal(1, resolver.ResolveCalls);
        if (contentDecided)
        {
            Assert.Empty(batch.Statuses);
        }
        else
        {
            Assert.Equal([Extra, SourceSlot], batch.Statuses.Keys.Order(StringComparer.Ordinal));
            Assert.All(batch.Statuses.Values, static status =>
            {
                Assert.Equal(ResolvedChildReadiness.Blocked, status.Readiness);
                Assert.Equal(Refused, status.SelectionReadiness.IssueCode);
            });
        }
    }

    /// <summary>
    /// A content-decided result that lacks a selected input, or belongs to another publication, is accepted by
    /// neither batch inspection nor session preparation.
    /// </summary>
    [Theory]
    [InlineData(false, InputSelectionReadinessIssueCodes.SelectionNotApplicable)]
    [InlineData(true, AuthoringSessionIssueCodes.StalePublication)]
    public void UnusableContentCompilationIsNotAccepted(bool otherPublication, string issueCode)
    {
        ScriptedResolver resolver = new(contentDecided: true, _ => new CompiledAuthoringWorkflowResolution(
            otherPublication ? CreateCapability(ExperienceIds.StandardMerge) : null, []), otherPublication);
        CompiledAuthoringWorkflowService service = new(resolver);
        CompiledAuthoringSelectedInput[] inputs = otherPublication
            ? [Selected(SourceSlot)]
            : [Selected(SourceSlot), Selected(Extra)];
        AuthoringSessionState session = new(ExperienceIds.StandardMerge);

        CompiledAuthoringInspectionBatch batch = service.InspectBatch(Ic, new AuthoringRevision(1), inputs);
        CompiledAuthoringSessionPreparation prepared = service.PrepareExactSession(Ic, session, inputs);

        Assert.Equal(issueCode, Assert.Single(batch.Issues).Code);
        Assert.Empty(batch.Statuses);
        Assert.Null(Assert.Single(batch.Catalog.Routes).ExactCapability);
        Assert.Equal(issueCode, Assert.Single(prepared.Issues).Code);
        Assert.Null(prepared.Inspection);
        Assert.Null(session.CurrentSnapshot);
    }

    /// <summary>A successful compilation must still contain every selected input.</summary>
    [Fact]
    public void BatchRejectsCompiledContractMissingASelectedSlot()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        ScriptedResolver resolver = new(contentDecided: false, _ => new CompiledAuthoringWorkflowResolution(capability, []));
        CompiledAuthoringWorkflowService service = new(resolver);

        CompiledAuthoringInspectionBatch batch = service.InspectBatch(
            Ic, new AuthoringRevision(1), [Selected(SourceSlot), Selected(Extra)]);

        CompositionIssue issue = Assert.Single(batch.Issues);
        Assert.Equal(InputSelectionReadinessIssueCodes.SelectionNotApplicable, issue.Code);
        Assert.Equal("The exact compilation does not contain every selected input.", issue.Message);
        Assert.Null(Assert.Single(batch.Catalog.Routes).ExactCapability);
        Assert.Equal(ResolvedChildReadiness.Blocked, batch.Statuses[Extra].Readiness);
    }

    /// <summary>
    /// A refused length-decided picker shows which selected input to remove when the rest still compiles;
    /// otherwise every selected input carries the compiler issue.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RefusedLengthSelectionPointsAtTheInputThatPreventsIt(bool restCompiles)
    {
        ResolvedCapability nearest = CreateCapability(ExperienceIds.StandardMerge);
        ScriptedResolver resolver = new(contentDecided: false, selected =>
            restCompiles && !selected.Contains(Extra)
                ? new CompiledAuthoringWorkflowResolution(nearest, [])
                : Refusal());
        CompiledAuthoringWorkflowService service = new(resolver);

        CompiledAuthoringSelectionSnapshot picker = service.ProjectSelection(
            Ic, new AuthoringRevision(1), [SourceSlot, Extra],
            new Dictionary<string, FileStamp>(StringComparer.Ordinal)
            {
                [SourceSlot] = FileStamp.FromBytes([1, 2, 3, 4]),
            });

        Assert.Equal(Refused, Assert.Single(picker.Issues).Code);
        Assert.Null(Assert.Single(picker.Catalog.Routes).ExactCapability);
        Assert.Null(Assert.Single(picker.Catalog.Routes).CompilationFingerprint);
        InputSelectionMemberReadiness source = picker.Slots.Single(static slot => slot.SlotId == SourceSlot);
        InputSelectionMemberReadiness extra = picker.Slots.Single(static slot => slot.SlotId == Extra);
        Assert.Equal(restCompiles ? ResolvedChildReadiness.Ready : ResolvedChildReadiness.Blocked, source.Readiness);
        Assert.Equal(restCompiles ? null : Refused, source.IssueCode);
        Assert.Equal(ResolvedChildReadiness.Blocked, extra.Readiness);
        Assert.Equal(InputSelectionNextActionKind.CorrectSelection, extra.NextAction!.Kind);
        Assert.Equal(
            restCompiles ? InputSelectionReadinessIssueCodes.SelectionNotApplicable : Refused, extra.IssueCode);
    }

    private static CompiledAuthoringSelectedInput Selected(string slotId)
    {
        return new CompiledAuthoringSelectedInput(slotId, slotId + ".bin", new byte[4]);
    }

    private static CompiledAuthoringWorkflowResolution Refusal()
    {
        return new CompiledAuthoringWorkflowResolution(
            null, [new CompositionIssue(Refused, "Synthetic refusal.")]);
    }

    // The source slot is the prerequisite; the extra slot is offered but absent from every compiled contract.
    private sealed class ScriptedResolver(
        bool contentDecided,
        Func<IReadOnlyCollection<string>, CompiledAuthoringWorkflowResolution> resolve,
        bool otherPublication = false) : ICompiledAuthoringWorkflowResolver
    {
        public string WorkflowId => ExperienceIds.StandardMerge;

        public int ResolveCalls { get; private set; }

        public CompiledAuthoringWorkflowDiscovery Discover(string icId)
        {
            ResolvedCapabilityRoute route = CreateRoute(ExperienceIds.StandardMerge);
            ResolvedCapability compiled = CreateCapability(ExperienceIds.StandardMerge);
            CapabilityRouteIdentity identity = contentDecided ? route.Identity : compiled.Identity;
            ResolutionToken token = contentDecided ? route.ResolutionToken : compiled.ResolutionToken;
            string fingerprint = contentDecided ? route.CapabilityFingerprint : compiled.CapabilityFingerprint;
            ReviewedDiscoveryExactMember member = new(identity.RouteId, fingerprint);
            ReviewedDiscoveryTransition transition = new(
                token, identity.WorkflowId, identity.IcId, identity.IcCountVariant, member, SourceSlot,
                [otherPublication ? new ReviewedDiscoveryExactMember(
                    compiled.Identity.RouteId, compiled.CapabilityFingerprint) : member]);
            return new CompiledAuthoringWorkflowDiscovery(
                contentDecided ? null : compiled,
                [SourceSlot, Extra],
                SourceSlot,
                transition,
                [new CompiledAuthoringInputBinding(SourceSlot, SourceSpace),
                    new CompiledAuthoringInputBinding(Extra, "extra-input")],
                contentDecided ? route : null);
        }

        public CompiledAuthoringWorkflowResolution ResolveExact(
            string icId,
            AuthoringRevision authoringRevision,
            CompilationPrerequisite prerequisite,
            IReadOnlyCollection<string> selectedSlotIds)
        {
            // Each kind arrives with what decides it: the captured content, or the length.
            Assert.Equal(contentDecided, prerequisite is ContentPrerequisite { Content: not null });
            Assert.Equal(!contentDecided, prerequisite is LengthPrerequisite { Length: not null });
            ResolveCalls++;
            return resolve(selectedSlotIds);
        }
    }
}
