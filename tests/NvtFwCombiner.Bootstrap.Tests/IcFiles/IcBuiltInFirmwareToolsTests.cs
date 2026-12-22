// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares the admitted immutable capture and the independent expected declarations.</summary>
public sealed class IcBuiltInFirmwareToolsFixture
{
    internal IcBuiltInFirmwareSource Ic { get; } = new(BuiltInIcTreeSource.Instance);
    internal IcRuleCatalog Catalog { get; } = Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(
        IcFileTreeLoader.Load(BuiltInIcTreeSource.Instance.Capture().Capture!.Sources)).Value;
}

/// <summary>Counts whole product equality and explicit per-item refusal; no partial value counts as equal.</summary>
public sealed class IcBuiltInFirmwareToolsTests(IcBuiltInFirmwareToolsFixture fixture)
    : IClassFixture<IcBuiltInFirmwareToolsFixture>
{

    /// <summary>The About observation is a genuine IC source; equality with old custody is intentionally impossible.</summary>
    [Fact]
    public void AdmissionUsesTheEmbeddedIcSourceAndToken()
    {
        BuiltInProfileAdmission? admission = fixture.Ic.ReadAdmissionStatus().Require().Current;

        Assert.Equal(new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.EmbeddedIc), admission);
        Assert.Equal("embedded-ic", admission!.SourceToken);
        Assert.Null(admission.RejectionCode);
    }

    /// <summary>A miss in the closed IC declarations cannot select the host catalog's invocation.</summary>
    [Fact]
    public void UnknownInvocationHasAnExactTypedRefusal()
    {
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            "ExternalInvocation[unknown].Declaration"), AssertMissing(fixture.Ic.ReadExternalInvocation("unknown"), "ExternalInvocation[unknown]"));
    }

    /// <summary>Block-based postbuild commands cannot impersonate a manifest input/output invocation.</summary>
    [Fact]
    public void PostbuildCommandsRefuseTheManifestProduct()
    {
        string processorId = BuiltInPostbuildProfileCatalog.All[0].ProcessorId;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            $"ExternalInvocation[{processorId}].InputOutputCommand"),
            AssertMissing(fixture.Ic.ReadExternalInvocation(processorId), $"ExternalInvocation[{processorId}]"));
    }

    private static BuiltInFirmwareSourceRefusal AssertMissing<T>(BuiltInFirmwareSourceResult<T> result, string factPrefix)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<T>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.StartsWith(factPrefix, refusal.Fact, StringComparison.Ordinal);
        Assert.Null(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        Assert.Empty(refusal.CompilationIssues);
        _ = Assert.Throws<InvalidDataException>(() => result.Require());
        return refusal;
    }
}
