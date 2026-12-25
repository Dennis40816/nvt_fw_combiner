using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles;

internal static class TpFlashHeaderVocabulary
{
    internal static TpFlashHeaderFieldSubject? Subject(string? value)
    {
        return value switch
        {
            "header" => TpFlashHeaderFieldSubject.Header,
            "ilm" => TpFlashHeaderFieldSubject.Ilm,
            "dlm" => TpFlashHeaderFieldSubject.Dlm,
            "data" => TpFlashHeaderFieldSubject.Data,
            "dlm-difference" => TpFlashHeaderFieldSubject.DlmDifference,
            "firmware-config" => TpFlashHeaderFieldSubject.FirmwareConfig,
            "ctrlram" => TpFlashHeaderFieldSubject.CtrlRam,
            "mp-ctrlram" => TpFlashHeaderFieldSubject.MpCtrlRam,
            _ => null,
        };
    }

    internal static TpFlashHeaderFieldRole? Role(string? value)
    {
        return value switch
        {
            "integrity-value" => TpFlashHeaderFieldRole.IntegrityValue,
            "destination-address" => TpFlashHeaderFieldRole.DestinationAddress,
            "size" => TpFlashHeaderFieldRole.Size,
            "tp-bin-start-address" => TpFlashHeaderFieldRole.TpBinStartAddress,
            "option" => TpFlashHeaderFieldRole.Option,
            _ => null,
        };
    }

    internal static TpFlashHeaderStoredAddressBasis? StoredAddressBasis(string? value)
    {
        return value switch
        {
            "absolute" => TpFlashHeaderStoredAddressBasis.Absolute,
            "tp-bin-offset" => TpFlashHeaderStoredAddressBasis.TpBinOffset,
            _ => null,
        };
    }
}
