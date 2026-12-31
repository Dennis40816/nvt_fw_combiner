// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus> ReadAdmissionStatus()
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus>.Refused(refused.Refusal)
            : new BuiltInFirmwareSourceResult<IBuiltInProfileAdmissionStatus>.Available(this);
    }

    public BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processorId);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile>.Refused(refused.Refusal);
        }
        BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> projected =
            Publication.ReadPostbuildProfiles();
        if (projected is BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>.Refused invalid)
        {
            return new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile>.Refused(invalid.Refusal);
        }
        LegacyCombinerPostbuildProfile[] matches = [.. projected.Require()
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
}
