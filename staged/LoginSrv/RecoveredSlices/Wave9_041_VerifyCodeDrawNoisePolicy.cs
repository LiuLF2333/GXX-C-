namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

/// <summary>
/// Source-order projection of LoginSrv.VerifyCodeUtils.MakeVerifyCode and
/// DrawBackGround. Delphi always paints the hatch background; dots and lines
/// inside DrawBackGround, and the later arbitrary curve, are gated by
/// DrawNoise.
/// </summary>
public interface IWave9_041_VerifyCodeDrawHost
{
    void SetAntiAliasSmoothing();
    void DrawHatchBackground();
    void DrawDotNoise();
    void DrawLineNoise();
    void DrawCaptchaTextAndWave();
    void DrawArbitraryShape();
}

public static class Wave9_041_VerifyCodeDrawNoisePolicy
{
    public static void MakeVerifyCode(bool drawNoise, IWave9_041_VerifyCodeDrawHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetAntiAliasSmoothing();
        host.DrawHatchBackground();
        if (drawNoise)
        {
            host.DrawDotNoise();
            host.DrawLineNoise();
        }

        host.DrawCaptchaTextAndWave();
        if (drawNoise)
            host.DrawArbitraryShape();
    }
}
