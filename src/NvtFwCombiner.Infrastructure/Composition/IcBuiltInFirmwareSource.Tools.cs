// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Diagnostics;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus()
    {
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus>.Refused(refused.Refusal);
        }
        BuiltInProfileAdmissionStatus status = new();
        status.Publish(new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.EmbeddedIc));
        return new BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus>.Available(status);
    }

    private BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> ReadDynamicPostbuild(
        IcRuleSelection selection, string icId)
    {
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcDisclosurePostbuildEnvelope[] envelopes = [.. catalog.Ics.Values
            .Select(static ic => ic.DisclosurePostbuild).OfType<IcDisclosurePostbuildEnvelope>()];
        IcStep[] active = [.. selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))];
        if (envelopes is not [IcDisclosurePostbuildEnvelope envelope] || active is not [IcStep { Run: { } run }] ||
            !catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) || invocation is not IcExternalInvocation external ||
            !selection.Facts.TryGetValue("ic-count", out IcFactValue? countFact))
        {
            return Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.PostbuildDeclaration");
        }
        try
        {
            IReadOnlyList<LegacyCombinerPostbuildProfile> profiles = BuiltInPostbuildProfileCatalog.Load(
                Encoding.UTF8.GetBytes(envelope.DocumentJson), envelope.SourceContentHash);
            LegacyCombinerPostbuildProfile[] matches = [.. profiles.Where(profile =>
                profile.IcId == icId && profile.ProcessorId == external.InvocationId)];
            long count = IcRuleSelector.ParseInteger(countFact);
            LegacyCombinerPostbuildPlanSelector[] selectors = matches is [LegacyCombinerPostbuildProfile selectedProfile]
                ? [.. selectedProfile.PlanSelectors.Where(candidate => count >= candidate.MinimumCount && count <= candidate.MaximumCount)] : [];
            return matches is [LegacyCombinerPostbuildProfile owner] && selectors is [LegacyCombinerPostbuildPlanSelector selectedSelector]
                ? new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Available(owner.ResolvePlan(selectedSelector))
                : Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.ExactPostbuildSelector");
        }
        catch (InvalidDataException)
        {
            return Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.PostbuildEnvelope");
        }
    }

    public BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processorId);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile>.Refused(refused.Refusal);
        }
        LegacyCombinerPostbuildProfile[] matches = [.. BuiltInPostbuildProfileCatalog.All
            .Where(profile => profile.ProcessorId == processorId)];
        return matches is [LegacyCombinerPostbuildProfile profile]
            ? new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile>.Available(profile)
            : Missing<LegacyCombinerPostbuildProfile>($"Postbuild[{processorId}].UniqueDeclaration");
    }

    public BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<TpFlashMapProfile>.Refused(refused.Refusal)
            : BuiltInTpFlashMapCatalog.TrySelect(icId, commonFwVersion, out TpFlashMapProfile? profile, out string? issue)
            ? new BuiltInFirmwareSourceResult<TpFlashMapProfile>.Available(profile!)
            : new BuiltInFirmwareSourceResult<TpFlashMapProfile>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.SelectionRejected, issue ?? $"TpFlashMap[{icId}]"));
    }

    public BuiltInFirmwareSourceResult<CtrlRamV2Route> ReadCtrlRamRoute(CtrlRamV2RouteKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Missing<CtrlRamV2Route>($"CtrlRamRoute[{key.IcId}/{key.PostbuildProcessorId}/{key.Branch}]." +
            "BundleId/ProfileId/ProfileVersion/ReportMetadataMapId/ReportMetadataPlan/MemoryLayoutContext/BranchAssociation");
    }

    public BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processorId);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile>.Refused(refused.Refusal);
        }
        IcExternalInvocation[] declarations = [.. _catalog.Value.Require().Invocations.Values
            .OfType<IcExternalInvocation>().Where(item => item.InvocationId == processorId)
            .OrderBy(static item => item.Id, StringComparer.Ordinal)];
        if (declarations.Length == 0)
        {
            return Missing<ExternalCombinerInvocationProfile>($"ExternalInvocation[{processorId}].Declaration");
        }
        ExternalCombinerInvocationProfile? result = null;
        foreach (IcExternalInvocation declaration in declarations)
        {
            if (declaration.Commands is not [IcToolCommand command] ||
                command.Parameters is not { Family: "input-output-file", Crc: { } crc, BOffset: > 0 } parameters ||
                !command.Blocks.IsEmpty || !declaration.Pre.IsEmpty || declaration.Placement is not null ||
                string.IsNullOrWhiteSpace(declaration.Tool.Version) || parameters.ArtifactOrder.IsEmpty)
            {
                return Missing<ExternalCombinerInvocationProfile>($"ExternalInvocation[{processorId}].InputOutputCommand");
            }
            string[] arguments = [parameters.Mode, crc,
                .. parameters.ArtifactOrder.Select(static id => "{staging.artifact." + id + "}"),
                ExternalCombinerStagingTokens.OutputBin,
                "0x" + parameters.BOffset.GetValueOrDefault().ToString("X", CultureInfo.InvariantCulture)];
            if (ExternalCombinerStagingTokens.FindArgumentTemplateErrors(arguments).Count != 0)
            {
                return new BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.ProjectionRejected, $"ExternalInvocation[{processorId}].ArgumentTemplate"));
            }
            ExternalCombinerInvocationProfile projected = new(declaration.InvocationId,
                declaration.ToolId + "-" + declaration.Tool.Version, parameters.Family, arguments);
            if (result is not null && (result.ToolBindingId != projected.ToolBindingId ||
                result.InputMode != projected.InputMode || !result.ArgumentTemplate.SequenceEqual(projected.ArgumentTemplate)))
            {
                return new BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.ProjectionRejected, $"ExternalInvocation[{processorId}].ConflictingDeclarations"));
            }
            result = projected;
        }
        return new BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile>.Available(result!);
    }

    internal BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts> ReadToolFacts(BuiltInFirmwareToolRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Refused(refused.Refusal);
        }
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, request.IcId, request.BindingId, request.Facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure failure)
        {
            return ToolRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, failure.Error);
        }
        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        try
        {
            ImmutableArray<IcBuiltInInvocationFacts>.Builder invocations = ImmutableArray.CreateBuilder<IcBuiltInInvocationFacts>();
            foreach (IcStep step in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post))
            {
                if (step.Run is { } run && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark) &&
                    catalog.Invocations[run] is IcExternalInvocation declaration)
                {
                    invocations.Add(ProjectInvocation(selection.Layout, declaration));
                }
            }
            return new BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Available(new(selection, invocations.ToImmutable()));
        }
        catch (IcBindingException exception)
        {
            return ToolRefusal(BuiltInFirmwareSourceRefusalKind.ProjectionRejected, exception.Error);
        }
    }

    private static IcBuiltInInvocationFacts ProjectInvocation(IcLayout layout, IcExternalInvocation declaration)
    {
        return new IcBuiltInInvocationFacts(declaration,
            IcRuleRanges.Resolve(layout, declaration.Stage),
            [.. declaration.MayRead.Select(endpoint => IcRuleRanges.Resolve(layout, endpoint))],
            [.. declaration.MayWrite.Select(endpoint => IcRuleRanges.Resolve(layout, endpoint))],
            [.. declaration.Commands.Select(command => new IcBuiltInCommandFacts(command.Id, command.Parameters,
                [.. command.Blocks.Select(block => new IcBuiltInBlockFacts(block,
                    block.From is null ? null : IcRuleRanges.Resolve(layout, block.From),
                    block.To is null ? null : IcRuleRanges.Resolve(layout, block.To)))]))],
            [.. declaration.Artifacts.Select(artifact => new IcBuiltInArtifactFacts(
                artifact.Id, artifact.Basename, IcRuleRanges.Resolve(layout, artifact.From)))]);
    }

    private static BuiltInFirmwareSourceResult<BuiltInFirmwareToolFacts>.Refused ToolRefusal(
        BuiltInFirmwareSourceRefusalKind kind, IcFileError error)
    {
        return new(new(kind, error.Subject ?? "Tools.Selection", error));
    }
}
