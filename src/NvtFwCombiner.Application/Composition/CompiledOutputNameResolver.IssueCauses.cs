// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal static partial class CompiledOutputNameResolver
{
    private static (CompositionIssue[] Issues, CompositionOutputNameIssueCause[] Causes) CreateIssueCauses(
        CompiledComposition composition,
        OutputNameTokenValue dpA,
        IReadOnlyList<OutputNameTokenValue> tokens)
    {
        List<CompositionIssue> issues = [];
        if (dpA.SourceAddressSpaceId is null)
        {
            issues.Add(new CompositionIssue(CompositionPlanningIssueCodes.OutputNamingDummyDp,
                $"Dummy DP: non-TP output regions are filled with 0x{composition.Plan.OutputInitialization.FillByte:X2}.", severity: CompositionIssueSeverity.Info));
        }
        List<CompositionOutputNameIssueCause> causes = [];
        foreach (OutputNameTokenValue value in tokens.Where(static token => token.Value is null))
        {
            OutputNamingTokenSummary token = value.Summary;
            CompositionIssue issue = new(CompositionPlanningIssueCodes.OutputNamingMetadataUnknown,
                $"AB Code filename token '{token.TokenId}' could not be read from its accepted immutable input snapshot; '{token.Value}' was used.",
                token.SourceAddressSpaceId, CompositionIssueSeverity.Warning);
            issues.Add(issue);
            CompiledInputSpaceBinding? binding = composition.V2Details.InputContract.SpaceBindings
                .FirstOrDefault(candidate => StringComparer.Ordinal.Equals(candidate.AddressSpaceId, token.SourceAddressSpaceId));
            causes.Add(new CompositionOutputNameIssueCause(issue,
                binding is null || !value.WasDecodedFromAcceptedSnapshot
                    ? new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, issue.Code, token.TokenId)
                    : new CompositionIssueCauseRef(CompositionIssueSource.Input,
                        InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, binding.SlotId),
                token.TokenId,
                token.SourceAddressSpaceId is null ? null : new CompositionIssueLocation(token.SourceAddressSpaceId, binding?.SlotId)));
        }
        return ([.. issues], [.. causes]);
    }
}
