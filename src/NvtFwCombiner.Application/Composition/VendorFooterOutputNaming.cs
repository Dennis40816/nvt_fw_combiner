// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Composition;

internal static class VendorFooterOutputNaming
{
    internal static string Apply(string fileName, VendorFooterDefinition footer)
    {
        string extension = Path.GetExtension(fileName);
        string stem = fileName[..(fileName.Length - extension.Length)];
        string suffix = "_" + footer.FileNameMark;
        return stem.EndsWith(suffix, StringComparison.Ordinal) ? fileName : stem + suffix + extension;
    }

    internal static OutputNameResolution Apply(OutputNameResolution name, VendorFooterDefinition? footer)
    {
        return footer is null
            ? name
            : name with
            {
                FileName = Apply(name.FileName, footer),
                Summary = name.Summary is not { } summary ? null : new OutputNamingSummary(
                    summary.RendererKind, summary.Template, Apply(summary.AutomaticFileName, footer),
                    Apply(summary.ActualFileName, footer), summary.IsExplicitOverride,
                    summary.DateSource, summary.ResolvedAtUtc, summary.Tokens, summary.Admission),
            };
    }
}
