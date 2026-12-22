// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Application.Tests.Diagnostics;

/// <summary>Embedded IC observation has its own stable source token and cannot carry a JSON fallback reason.</summary>
public sealed class BuiltInProfileAdmissionEmbeddedIcTests
{
    /// <summary>Each source keeps its own token, including the existing protocol values.</summary>
    [Theory]
    [InlineData(BuiltInProfileAdmissionSource.Prebuilt, "prebuilt")]
    [InlineData(BuiltInProfileAdmissionSource.Json, "json")]
    [InlineData(BuiltInProfileAdmissionSource.EmbeddedIc, "embedded-ic")]
    public void SourceTokenRepresentsTheActualSource(BuiltInProfileAdmissionSource source, string token)
    {
        BuiltInProfileAdmission admission = new(source);

        Assert.Equal(token, admission.SourceToken);
        Assert.Null(admission.RejectionReason);
        Assert.Null(admission.RejectionCode);
    }

    /// <summary>A successful IC capture cannot be represented as accepted custody plus an old pack rejection.</summary>
    [Fact]
    public void EmbeddedIcCannotCarryAPackRejection()
    {
        _ = Assert.Throws<ArgumentException>(() => new BuiltInProfileAdmission(
            BuiltInProfileAdmissionSource.EmbeddedIc, BuiltInProfileAdmissionRejectionReason.Missing));
    }
}
