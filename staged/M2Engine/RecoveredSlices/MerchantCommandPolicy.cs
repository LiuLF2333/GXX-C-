using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Price-related merchant state read by TMerchant.GetUserPrice.</summary>
public readonly record struct MerchantUserPriceContext(
    bool IsCastleMerchant,
    bool CastleExists,
    int MerchantPriceRate,
    int CastleMemberPriceRate);

/// <summary>
/// Host query for TUserCastle.IsMasterGuild(TGuild(PlayObject.m_MyGuild)). It is only queried
/// when the merchant is configured as a castle merchant and has a castle instance.
/// </summary>
public interface IMerchantGuildPriceHost
{
    bool IsCurrentUserGuildMaster();
}

/// <summary>
/// Exact pricing branch from M2Engine/ObjNpc.pas TMerchant.GetUserPrice. Castle guild masters
/// get a configured member rate, rounded before enforcing the 60% floor; every other path uses
/// the merchant's ordinary rate. Delphi Round uses the default ties-to-even rounding mode.
/// </summary>
public static class MerchantCommandPolicy
{
    public static int GetUserPrice(
        int itemPrice,
        MerchantUserPriceContext context,
        IMerchantGuildPriceHost guildHost)
    {
        ArgumentNullException.ThrowIfNull(guildHost);

        int effectiveRate;
        if (context.IsCastleMerchant && context.CastleExists && guildHost.IsCurrentUserGuildMaster())
        {
            double memberRate = context.MerchantPriceRate * ((double)context.CastleMemberPriceRate / 100.0);
            effectiveRate = Math.Max(60, RoundLikeDelphi(memberRate));
        }
        else
        {
            effectiveRate = context.MerchantPriceRate;
        }

        // Keep Delphi's operation order: real division by 100, then multiply, then Round.
        double adjusted = ((double)itemPrice / 100.0) * effectiveRate;
        return RoundLikeDelphi(adjusted);
    }

    private static int RoundLikeDelphi(double value)
    {
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        if (rounded < int.MinValue || rounded > int.MaxValue)
            throw new OverflowException("The Delphi GetUserPrice result is outside the Integer range.");
        return (int)rounded;
    }
}
