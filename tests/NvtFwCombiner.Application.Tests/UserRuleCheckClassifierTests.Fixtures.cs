using System.Collections.Immutable;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Shared synthetic resolved facts and complete diagnostic assertions.</summary>
public sealed partial class UserRuleCheckClassifierTests
{
    private static FirmwareAddressedRange Range(string space, long start, long length)
    {
        return new FirmwareAddressedRange(space, new ByteRange(start, length));
    }

    private static UserRuleResolvedLayout Layout()
    {
        return new UserRuleResolvedLayout("flash", 16, [16, 32], [], []);
    }

    private static UserRuleCheckRequest Request(ImmutableArray<UserRuleStepFacts> steps)
    {
        return new UserRuleCheckRequest(Layout(), steps);
    }

    private static UserRuleStepFacts Write(string id, long start, long length)
    {
        return new UserRuleStepFacts(id) { Writes = [Range("flash", start, length)] };
    }

    private static UserRuleStepFacts Read(long? inputLength, byte? padding = null, long start = 8, long length = 8)
    {
        return new UserRuleStepFacts("read")
        {
            Reads = [new UserRuleRead("dp", Range("dp-input", start, length), inputLength, padding)],
        };
    }

    private static UserRuleCheckRequest ScriptFailure(UserRuleScriptStatus status)
    {
        int? exitCode = status == UserRuleScriptStatus.NonZeroExit ? 7 : null;
        return Request([new UserRuleStepFacts("script")
        {
            Script = new UserRuleScriptOutcome(status, exitCode, null, null, []),
        }]);
    }

    private static UserRuleCheckRequest ScriptSuccess(long before, long after, ImmutableArray<FirmwareAddressedRange> changed)
    {
        return Request([Write("script", 4, 4) with
        {
            Script = new UserRuleScriptOutcome(UserRuleScriptStatus.Succeeded, 0, before, after, changed),
        }]);
    }

    private static UserRuleCheckRequest WithIntegrity(UserRuleIntegrityKind kind)
    {
        return Request([Write("write", 4, 4)]) with
        {
            Layout = Layout() with { Integrity = [new UserRuleIntegrity("check", kind, [Range("flash", 6, 4)])] },
        };
    }

    private static UserRuleCheckRequest WithAccess(RegionAccessKind access)
    {
        return Request([Write("write", 4, 4)]) with
        {
            Layout = Layout() with { Regions = [new UserRuleRegion("reserved", Range("flash", 6, 4), access)] },
        };
    }

    private static CompositionIssueUserRuleDetail Detail(CompositionIssueReference issue)
    {
        return Assert.IsType<CompositionIssueUserRuleDetail>(issue.Detail);
    }

    private static void AssertIssue(
        CompositionIssueReference actual, UserRuleCheckKind kind, string code, string severity,
        string subject, UserRuleCheckEvidence evidence, CompositionIssueLocation[] locations, string variant = "",
        string? operationId = null)
    {
        CompositionIssueUserRuleDetail detail = Detail(actual);
        Assert.Equal(kind, detail.Kind);
        Assert.Equal(new CompositionIssueCauseRef(CompositionIssueSource.UserRule, code, subject, variant,
            locations.FirstOrDefault()), actual.Cause);
        Assert.Equal(severity, actual.Severity);
        Assert.Equal(locations, actual.Locations);
        Assert.Equal(code, detail.Issue.Code);
        Assert.Equal(severity, detail.Issue.Severity);
        Assert.Equal(operationId ?? locations.FirstOrDefault()?.OperationId, detail.Issue.OperationId);
        Assert.NotEmpty(detail.Issue.Message);
        Assert.Equivalent(evidence, detail.Evidence, strict: true);
    }
}
