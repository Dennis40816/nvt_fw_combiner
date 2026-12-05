// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.TestSupport;

// In-memory adoption candidate only: never substitutes for published source declarations or pins.
internal static class IcOverlayCandidate
{
    internal static IcRuleSelection Adopt(IcRuleSelection selection)
    {
        IcStep tp = selection.Plan.Steps[1];
        ImmutableArray<IcEndpoint> sources = [new IcEndpoint.WholeInput("dp-input", selection.Plan.Mark), tp.From!];
        if (selection.Plan.UsesInputs.Contains("ldc-input", StringComparer.Ordinal))
        {
            sources = sources.Add(new IcEndpoint.WholeInput("ldc-input", selection.Plan.Mark));
        }
        SourceEnvelopeProfileBinding envelope = new("dp-input", "dp-container", selection.Layout.Id, false,
            [0x40000, 0x80000, 0x100000], "DP_NONSTANDARD_SIZE_WARNING");
        return selection with
        {
            Layout = selection.Layout with { SourceEnvelope = new IcSourceEnvelope(envelope, false, selection.Plan.Mark) },
            Plan = selection.Plan with
            {
                Initial = selection.Plan.Initial with
                {
                    Fill = 0xFF,
                    Length = new IcExtent(null, null, null) { LongestInputLength = true },
                },
                Steps = [new IcStep(IcStepKind.Overlay, "overlay-selected-inputs", new IcWhen([]), OverlapPolicy.Reject, selection.Plan.Mark)
                {
                    OverlaySources = sources,
                    To = new IcEndpoint.Region("output-image", "dp-container", 0, null, selection.Plan.Mark),
                }],
            },
        };
    }
}
