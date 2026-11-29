// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataProjector
{
    private static FirmwareTpFlashHeaderDefinition? Header(Reader source, string localSpace)
    {
        YamlNode[] semantics = [.. source.List("semantics")];
        YamlNode[] spans = [.. source.List("spans")];
        YamlNode[] series = [.. source.List("series")];
        YamlNode[] groups = [.. source.List("groups")];
        if (semantics.Length == 0 && spans.Length == 0 && series.Length == 0 && groups.Length == 0)
        {
            return null;
        }

        if (spans.Length == 0)
        {
            throw Error(source.Node, IcFileErrorCode.MissingField, "spans");
        }

        FirmwareMetadataFieldSeries[] projectedSeries = [.. series.Select(Series)];
        FirmwareMetadataNamedSpan[] projectedSpans = [.. spans.Select(node =>
        {
            Reader span = new(node);
            FirmwareMetadataNamedSpan value = new(span.String("id"), LocalRange(span.Get("at"), localSpace));
            span.Finish();
            return value;
        })];
        FirmwareTpFlashHeaderFieldSemantics[] projectedSemantics = [.. semantics.Select(node => Semantics(node, projectedSeries))];
        return new FirmwareTpFlashHeaderDefinition(projectedSpans, projectedSemantics, projectedSeries, groups.Select(Group));
    }

    private static FirmwareTpFlashHeaderFieldSemantics Semantics(YamlNode node, FirmwareMetadataFieldSeries[] series)
    {
        Reader source = new(node);
        string id = source.String("id");
        string span = source.String("span");
        TpFlashHeaderFieldSubject subject = source.String("subject") switch
        {
            "header" => TpFlashHeaderFieldSubject.Header,
            "ilm" => TpFlashHeaderFieldSubject.Ilm,
            "dlm" => TpFlashHeaderFieldSubject.Dlm,
            "data" => TpFlashHeaderFieldSubject.Data,
            "dlm-difference" => TpFlashHeaderFieldSubject.DlmDifference,
            "firmware-config" => TpFlashHeaderFieldSubject.FirmwareConfig,
            "ctrlram" => TpFlashHeaderFieldSubject.CtrlRam,
            "mp-ctrlram" => TpFlashHeaderFieldSubject.MpCtrlRam,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "subject"),
        };
        TpFlashHeaderFieldRole role = source.String("role") switch
        {
            "integrity-value" => TpFlashHeaderFieldRole.IntegrityValue,
            "destination-address" => TpFlashHeaderFieldRole.DestinationAddress,
            "size" => TpFlashHeaderFieldRole.Size,
            "tp-bin-start-address" => TpFlashHeaderFieldRole.TpBinStartAddress,
            "option" => TpFlashHeaderFieldRole.Option,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "role"),
        };
        string? space = source.OptionalString("space");
        string? basis = source.OptionalString("basis");
        FirmwareTpFlashHeaderStoredAddressSemantics? address = space is null && basis is null ? null :
            new FirmwareTpFlashHeaderStoredAddressSemantics(space ?? throw Error(node, IcFileErrorCode.MissingField, "space"),
                basis switch
                {
                    "absolute" => TpFlashHeaderStoredAddressBasis.Absolute,
                    "tp-bin-offset" => TpFlashHeaderStoredAddressBasis.TpBinOffset,
                    _ => throw Error(node, IcFileErrorCode.InvalidField, "basis"),
                });
        // Membership is an explicit index fact, not an index inferred from an id.
        FirmwareMetadataFieldSeriesMember? member = series.SelectMany(static item => item.Members)
            .FirstOrDefault(candidate => candidate.FieldId == id);
        int? index = source.Maybe("logical-index") is { } declared ? checked((int)Integer(declared)) : member?.Index;
        source.Finish();
        return new FirmwareTpFlashHeaderFieldSemantics(id, span, subject, role, index, address);
    }

    private static FirmwareMetadataFieldSeries Series(YamlNode node)
    {
        Reader source = new(node);
        string id = source.String("id");
        FirmwareMetadataFieldSeriesMember[] members = [.. source.List("entries").Select(entry =>
        {
            Reader item = new(entry);
            string field = item.String("field");
            int index = checked((int)Integer(item.Get("index")));
            item.Finish();
            return new FirmwareMetadataFieldSeriesMember(index, field);
        })];
        FirmwareMetadataFieldSeriesApplicability[] cases = [.. source.List("cases").Select(entry =>
        {
            Reader item = new(entry);
            Reader when = new(item.Get("when"));
            if (when.String("fact") != "ic-count" || when.String("kind") != "equals")
            {
                throw Error(when.Node, IcFileErrorCode.InvalidCondition, "series.ic-count");
            }

            int count = checked((int)Integer(when.Get("equals")));
            when.Finish();
            int[] indices = [.. Items(item.Get("indices")).Select(value => checked((int)Integer(value)))];
            item.Finish();
            return new FirmwareMetadataFieldSeriesApplicability(count, indices);
        })];
        source.Finish();
        return new FirmwareMetadataFieldSeries(id, members, cases);
    }

    private static FirmwareMetadataFieldGroup Group(YamlNode node)
    {
        Reader source = new(node);
        string id = source.String("id");
        List<string> fields = [];
        List<string> series = [];
        foreach (YamlNode entry in source.List("members"))
        {
            Reader member = new(entry);
            string? field = member.OptionalString("field");
            string? seriesId = member.OptionalString("series-ref");
            if ((field is null) == (seriesId is null))
            {
                throw Error(entry, IcFileErrorCode.InvalidField, "members");
            }

            if (field is not null)
            {
                fields.Add(field);
            }
            else if (seriesId is not null)
            {
                series.Add(seriesId);
            }

            member.Finish();
        }

        source.Finish();
        return new FirmwareMetadataFieldGroup(id, fields, series);
    }
}
