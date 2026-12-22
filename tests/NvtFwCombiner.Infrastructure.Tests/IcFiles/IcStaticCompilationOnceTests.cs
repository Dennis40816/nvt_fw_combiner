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
        IcRuleCatalog catalog = source.Catalog.Require();
        IcCatalogSelectionDeclaration declaration = catalog.PublishedRoutes.First(row => row.RouteId == identity.RouteId)
            .Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        IcRuleCompileRequest request = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);

        BuiltInFirmwareSourceResult<IcPublishedPlanBinding> expected = source.CompilePublishedPlanBinding(identity, declaration, request);
        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> actual = source.ReadCompiledRoute(identity);

        Assert.Equal(2, count);
        BuiltInFirmwareSourceRefusal expectedRefusal = Assert.IsType<
            BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused>(expected).Refusal;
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
            return IcRuleCompiler.Compile(sourceCatalog, selected, compileRequest with { Inputs = [] });
        }
    }
}
