using GameOfGeeM2.CSharp.LoginSrv;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// M2Engine-specific entry point for the shared CAPTCHA rasterizer.
/// The M2 Delphi unit always draws hatch, dot and line background noise; its
/// DrawNoise argument controls only the final arbitrary-curve overlay.
/// LoginSrv uses a different policy and continues to call VerifyCodeUtils directly.
/// </summary>
public static class M2VerifyCodeUtils
{
    /// <summary>
    /// Draws the supplied verification code using the M2Engine source policy.
    /// A real renderer remains a required host dependency.
    /// </summary>
    public static void MakeVerifyCode(
        string code,
        IVerifyCodeRenderer renderer,
        VerifyFont font,
        int waveValue,
        int inflateRectValue = -3,
        IVerifyCodeRandom? random = null,
        bool drawNoise = true)
    {
        VerifyCodeUtils.MakeVerifyCode(
            code,
            renderer,
            font,
            waveValue,
            drawNoise: drawNoise,
            inflateRectValue: inflateRectValue,
            random: random,
            drawBackgroundNoise: true);
    }
}
