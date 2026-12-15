# M2Engine verification-code facade

`M2VerifyCodeUtils` binds the M2-specific `MakeVerifyCode` call to the already-migrated shared drawing algorithms. The M2 Delphi source always draws the hatch background and its dot/line noise; its `DrawNoise` argument only controls the final arbitrary curve. LoginSrv retains its own `drawNoise` policy.

The renderer and bitmap remain required host dependencies. This check uses a recording rasterizer and verifies that the M2 facade keeps hatch, dots, lines, CAPTCHA text and wave handling while omitting the final curve. It does not claim that an HGE/VCL replacement renderer is available.

Run on .NET 10:

```powershell
dotnet run --project validation/wave27/m2_verify_code/M2.VerifyCode.Check.csproj -c Release
```
