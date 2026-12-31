// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Counts real compiler calls without retaining plans between static route reads.</summary>
public sealed class IcStaticCompilationOnceTests(ITestOutputHelper output)
{
    /// <summary>Admission and publication share one compile; another read compiles independently.</summary>
    [Theory]
    [InlineData("NT51919", "nt51919-standard-merge-256k")]
    [InlineData("NT51926", "nt51926-standard-merge-256k")]
    public void StaticRouteCompilesOncePerRead(string icId, string mapId)
    {
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.StandardMerge, "selector-free", mapId);
        List<IcCompiledRulePlan> compiled = [];
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, compileStaticPlan: Compile);

        CanonicalCompiledRoute first = source.ReadCompiledRoute(identity).Require();
        int firstCount = compiled.Count;
        CanonicalCompiledRoute second = source.ReadCompiledRoute(identity).Require();

        output.WriteLine($"{identity.RouteId}: first read={firstCount}; two reads={compiled.Count}");
        Assert.Equal(1, firstCount);
        Assert.Equal(2, compiled.Count);
        Assert.Same(compiled[0].Plan, first.Composition.Plan);
        Assert.Same(compiled[1].Plan, second.Composition.Plan);
        Assert.NotSame(first.Composition.Plan, second.Composition.Plan);

        IcFileResult<IcCompiledRulePlan> Compile(IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
        {
            IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, selection, request);
            compiled.Add(Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(result).Value);
            return result;
        }
    }

    /// <summary>A real compilation error retains the admission refusal and text during publication.</summary>
    [Fact]
    public void CompilationFailureRetainsAdmissionRefusal()
    {
        CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.StandardMerge,
            "selector-free", "nt51919-standard-merge-256k");
        int count = 0;
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, compileStaticPlan: CompileWithoutInputs);
        IcFileError? error = null;

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> actual = source.ReadCompiledRoute(identity);

        Assert.Equal(1, count);
        IcFileError compileError = Assert.IsType<IcFileError>(error);
        BuiltInFirmwareSourceRefusal expectedRefusal = new(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
            compileError.Subject ?? "PublishedPlan.Compilation", compileError)
        {
            CompilationIssues = compileError.CompilationIssues,
        };
        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> expected =
            new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(expectedRefusal);
        BuiltInFirmwareSourceRefusal actualRefusal = Assert.IsType<
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(actual).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, actualRefusal.Kind);
        Assert.Equal(expectedRefusal, actualRefusal);
        Assert.Equivalent(expected.GetIssues(), actual.GetIssues(), strict: true);
        Assert.Equal(Assert.Throws<InvalidDataException>(expected.Require).Message,
            Assert.Throws<InvalidDataException>(actual.Require).Message);

        IcFileResult<IcCompiledRulePlan> CompileWithoutInputs(
            IcRuleCatalog sourceCatalog, IcRuleSelection selected, IcRuleCompileRequest compileRequest)
        {
            count++;
            IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(sourceCatalog, selected, compileRequest with { Inputs = [] });
            error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(result).Error;
            return result;
        }
    }
}
