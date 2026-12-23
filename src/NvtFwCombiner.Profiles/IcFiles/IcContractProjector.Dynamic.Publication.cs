// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

// The publication owner holds route associations. Neither geometry nor a
// matching firmware version establishes a counterpart or a logical family.
internal sealed partial record IcPublishedRoute
{
    internal PlanKindTraits Traits => PlanKindTraits.For(Publication.Axes.WorkflowId);
    internal IcDynamicRoutePublication? DynamicPublication { get; init; }
}

internal abstract record IcDynamicRoutePublication;

internal sealed record IcLogicalPublication(string? FamilyId) : IcDynamicRoutePublication;

// A CtrlRAM route names at most one Standard Merge counterpart of each kind, and banks add a composite profile.
internal sealed record IcReferencePublication(IcDynamicCounterpart? Report, IcDynamicCounterpart? Memory,
    IcCompositeProfile? Composite) : IcDynamicRoutePublication;

internal sealed record IcCompositeProfile(string Id, string Version);

internal sealed record IcDynamicCounterpart(string RouteId, string MapId);

internal sealed partial record IcPublishedProfile
{
    internal IcNumberInputMode? IcNumberInputMode { get; init; }
}

internal static partial class IcContractProjector
{
    internal static IcNumberInputMode? ReadPublishedNumberInputMode(YamlNode node)
    {
        return OptionalText(node, "ic-number-input-mode") switch
        {
            null => null,
            "single-selector" => IcNumberInputMode.SingleSelector,
            "cascade-selector" => IcNumberInputMode.CascadeSelector,
            "numeric-selector" => IcNumberInputMode.NumericSelector,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "Profile.IcNumberInputMode"),
        };
    }

    internal static IcDynamicRoutePublication? ReadDynamicPublication(YamlNode route)
    {
        if (Optional(route, "dynamic-publication") is not { } node)
        {
            return null;
        }
        PlanKindTraits traits = PlanKindTraits.For(Text(route, "workflow"));
        if (traits.IsCtrlRam && (Optional(node, "report-metadata-routes") is null || Optional(node, "memory-layout-routes") is null))
        {
            throw Error(node, IcFileErrorCode.MissingField, "DynamicPublication.Counterparts");
        }
        ImmutableArray<IcDynamicCounterpart> report = ReadCounterparts(node, "report-metadata-routes");
        ImmutableArray<IcDynamicCounterpart> memory = ReadCounterparts(node, "memory-layout-routes");
        string? family = OptionalText(node, "logical-family-id");
        string? compositeId = OptionalText(node, "composite-profile-id");
        string? compositeVersion = OptionalText(node, "composite-profile-version");
        return (!traits.IsCtrlRam && (!report.IsEmpty || !memory.IsEmpty || compositeId is not null || compositeVersion is not null)) ||
            (!traits.IsLogical && family is not null) || (compositeId is null) != (compositeVersion is null)
            ? throw Error(node, IcFileErrorCode.InvalidField, "DynamicPublication.WorkflowBindings")
            : report.Length > 1 || memory.Length > 1
                ? throw Error(node, IcFileErrorCode.InvalidField, "DynamicPublication.Counterparts")
                : traits.IsLogical ? new IcLogicalPublication(family)
                : traits.IsCtrlRam ? new IcReferencePublication(report.FirstOrDefault(), memory.FirstOrDefault(),
                    compositeId is { } id && compositeVersion is { } version ? new IcCompositeProfile(id, version) : null)
                : null;
    }

    private static ImmutableArray<IcDynamicCounterpart> ReadCounterparts(YamlNode node, string key)
    {
        return [.. Items(node, key).Select(item => new IcDynamicCounterpart(Text(item, "route-id"), Text(item, "map-id")))];
    }
}
