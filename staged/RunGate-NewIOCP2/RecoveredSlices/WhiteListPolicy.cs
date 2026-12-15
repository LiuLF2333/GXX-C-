namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Adapter for the encrypted string helper used by GateShare.CheckInWhiteList.</summary>
public interface IWhiteListDecoder
{
    string Decode(string encrypted);
}

/// <summary>
/// Ports GateShare.CheckInWhiteList. The source decrypts ten embedded strings in order and
/// accepts either the decoded value or the same value prefixed by '!'; comparison is
/// case-insensitive and the scan stops on the first match.
/// </summary>
public static class WhiteListPolicy
{
    private static readonly string[] EncryptedEntries =
    [
        @"P@E]ICdqYbuTVs=FUPHpYqYCM`aIMCLtOrioMBuLXqIgJRuKTQ`gP?MbNpqqR@eDQ@AoQPasQBedMPLqMQXpHoMcKOp",
        @"P@E]ICdqYbuTVs=FUPHpYqYCM`iHLoMpQpYCOPmOTbQgY`IDY?LgUOLtNrIrU^ynIpe?URmeHCA`Qo=BZ`aSNoTkNqHsO^yOVrXyKL",
        @"Pr\mL_\tQAYHZ?AJORihI@mfLaaUQRYsOoIuO?AIIcQcXa`lY^yfH^y`PBxmXAYPV`yuOsPoLPesHSIiWrUcI?AoN@UcIA<pJSUvV<",
        @"PraaFsM?LS=aVOAJORihI@mfM?HkIoTtOricFs@sXBeoINibLry@NruITPueWpIEZQeFLpy?PBdlMBmgY?A@NOYMKOp",
        @"PBXlXOanRPacQBioNQItOPmALSIMXO]qOPUeXQEURC=IMO]sUNieQb\pX`ifU?UCToQrHrqoXoahN@q>IbaPY@QeYreJLaU?N@UGX`yAHsMjGqMUOoU=LsMHW?aMPOpy",
        @"Fo`oYsTuRNycNpMOPQIQHbE@Y?]TMPU=OpQELaURHqYuH?YNWSeuP_PgMpHtJRUlVAeLHbe^XoMkIs\pHOUENRugOSeTQ@`gNaHmR`efMa=aJRe^ZQEFHrukNC=JMQEvLO<qOpAvX@eTLOpy",
        @"RQeSVOYmFrXqYQTpHBmdV@uQYsQHQb]dPpM>O_EiRBduIPISPpmQXoYIXcemYQ=bW`loJO`mIaImIbI]JPERRbQJPa=_NQM`WA=DVoAFOqMoNCECIPALNL",
        @"MOXuPRyOTrU^Oo]uPq]cYPqBVB]TH?AURQQbURefYNy_VO=gIsUSOC]aV`]hI`yHWA`oU_QKYCQvXPhmNb]^UriaUO=tWqLpZbXyKL",
        @"UqMgLcHlXQaGPaUFUPHpYqYCM`]FH@etOrirL_apOpprZCUAMcY=WoLtNrIrU`mcUpqvJCUIVqYeQAYRQa=EORLmFqPsOrERVoLkVryEHaIdHS=F",
        @"HRaOMRqrMrmfIsMdR?<mRQaQTriKVsUCHsduWaEeI`e]Xs]lYqdkWoXgXbMeYCaVJBECWqIIQC`gMcUbLsPtV<"
    ];

    public static bool IsWhitelisted(string? value, IWhiteListDecoder decoder)
    {
        ArgumentNullException.ThrowIfNull(decoder);
        if (value is null) return false;
        foreach (var encrypted in EncryptedEntries)
        {
            var decoded = decoder.Decode(encrypted);
            if (string.Equals(value, decoded, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "!" + decoded, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static IReadOnlyList<string> EncryptedCandidates => EncryptedEntries;
}
