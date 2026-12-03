// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private BuiltInFirmwareSourceResult<IcRuleSelection>.Refused StaleDynamicSelection()
    {
        return new(_source.Missing<IcRuleSelection>("Dynamic.ExactPublishedSelection").Refusal with
        {
            CompilationIssues = [new CompositionIssue("profile.v2.selection.stale", "The declaration does not belong to the current IC selection.")],
        });
    }
}
