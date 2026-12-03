// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial record BuiltInFirmwareSourceRefusal
{
    internal IcPublishedPlanRefusal? PlanBindingRefusal { get; init; }
}
