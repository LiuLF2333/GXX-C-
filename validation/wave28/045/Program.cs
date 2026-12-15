using GameOfGeeM2.CSharp.LoginSrv;
using GameOfGeeM2.CSharp.M2Engine;
var defaults = new RecordingRenderer();
M2VerifyCodeUtils.MakeVerifyCode("A7", defaults, new VerifyFont("Test", 12, 0, 0), 0, random: new ZeroRandom());
Check(defaults.Curves == 1, "M2 omitted DrawNoise uses Delphi default true");
Check(defaults.Ellipses > 0 && defaults.Lines > 0, "M2 always paints background noise");
var suppressed = new RecordingRenderer();
M2VerifyCodeUtils.MakeVerifyCode("A7", suppressed, new VerifyFont("Test", 12, 0, 0), 0, random: new ZeroRandom(), drawNoise: false);
Check(suppressed.Curves == 0, "explicit false suppresses curve overlay");
Check(suppressed.Ellipses > 0 && suppressed.Lines > 0, "background noise stays enabled");
Console.WriteLine("M2VerifyCodeUtils default policy checks passed.");
static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException("FAILED: " + message); }
sealed class ZeroRandom : IVerifyCodeRandom { public int Next(int maxExclusive) => 0; }
sealed class RecordingBitmap(int width, int height) : IVerifyCodeBitmap {
 private readonly int[] _pixels = new int[checked(width * height)]; public int Width { get; } = width; public int Height { get; } = height;
 public int GetPixel(int x, int y) => _pixels[checked(y * Width + x)]; public void SetPixel(int x, int y, int color) => _pixels[checked(y * Width + x)] = color; public void Dispose() { }
}
sealed class RecordingRenderer : IVerifyCodeRenderer {
 public VerifyRect ClipRect => new(0,0,100,40); public int Width => 100; public int Height => 40; public int Curves { get; private set; } public int Ellipses { get; private set; } public int Lines { get; private set; }
 public int ColorToRgb(int c) => c; public void SetSmoothingMode(VerifySmoothingMode m) { } public void SetTextRenderingHint(VerifyTextRenderingHint h) { }
 public void FillHatchRectangle(VerifyRect r, VerifyHatchStyle s, uint f, uint b) { } public void FillEllipse(float x,float y,float w,float h,uint f,uint b)=>Ellipses++; public void DrawLine(float x1,float y1,float x2,float y2,uint c,float w)=>Lines++; public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> p,float t,uint c,float w)=>Curves++;
 public IVerifyCodeBitmap CreateBitmap(int w,int h)=>new RecordingBitmap(w,h); public void FillBitmap(IVerifyCodeBitmap b,int c) { } public bool IsFontFamilyAvailable(string n,byte s)=>true;
 public void FillStringPath(IVerifyCodeBitmap b,string t,string n,byte s,float z,VerifyRectF r,VerifyStringAlignment ha,VerifyStringAlignment va,VerifyHotkeyPrefix hp,uint c)=>b.SetPixel(1,1,unchecked((int)c)); public void DrawBitmapColorKey(IVerifyCodeBitmap s,int x,int y,int c) { }
}
