namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Drawing operations needed to preserve VerifyCodeUtils.MakeVerifyCode ordering.</summary>
public interface IVerifyCodeNoiseHost
{
    void SetAntiAliasSmoothing();
    void DrawBackgroundAndHatchNoise();
    void DrawCaptchaTextAndWave();
    void DrawArbitraryShapeNoise();
}

/// <summary>
/// Ports the top-level MakeVerifyCode call order from M2Engine/VerifyCodeUtils.pas.
/// DrawNoise controls only the final arbitrary curve; background dots and lines are
/// always drawn by DrawBackGround regardless of that option.
/// </summary>
public static class VerifyCodeNoisePolicy
{
    public static void MakeVerifyCode(bool drawNoise, IVerifyCodeNoiseHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetAntiAliasSmoothing();
        host.DrawBackgroundAndHatchNoise();
        host.DrawCaptchaTextAndWave();
        if (drawNoise)
            host.DrawArbitraryShapeNoise();
    }
}
