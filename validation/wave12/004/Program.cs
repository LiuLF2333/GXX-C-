using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.MagicBall;
using GameTexture = GameOfGeeM2.CSharp.ClientHge.DxComponent.GameTexture;
using IGameImages = GameOfGeeM2.CSharp.ClientHge.DxComponent.IGameImages;
using IGameTexture = GameOfGeeM2.CSharp.ClientHge.DxComponent.IGameTexture;
using ImageType = GameOfGeeM2.CSharp.ClientHge.DxComponent.ImageType;

foreach (var (alignment, expected) in new[]
{
    (MagicBallValueAlignment.Left, new BallRect(0, 0, 15, 10)),
    (MagicBallValueAlignment.Right, new BallRect(0, 0, 10, 10)),
    (MagicBallValueAlignment.Top, new BallRect(0, 0, 10, 15)),
    (MagicBallValueAlignment.Bottom, new BallRect(0, 0, 10, 10))
})
{
    var canvas = new RecordingCanvas();
    var images = new TestImages();
    images.Set(1, new GameTexture(10, 10));
    images.Set(2, new GameTexture(10, 10));
    var ball = new TDxMagicBall(canvas, () => new BallRect(0, 0, 100, 100), () => 0)
    {
        BallType = MagicBallType.Hp,
        ValueAlignment = alignment,
        OnGetHumAbility = SetOverMaxHp
    };
    ball.AloneSetting.Full = 1;
    ball.AloneSetting.EffectStart = 2;
    ball.AloneSetting.EffectImageCount = 1;
    ball.AloneSetting.EffectPlayInterval = 200;
    ball.AloneSetting.OnGetImage = (object sender, ImageType type, ref IGameImages? target) => target = images;

    ball.Paint();

    Check(canvas.Calls.Count == 2, $"{alignment}: fill and effect draw through production Paint()");
    Check(canvas.Calls[0].Source == expected,
        $"{alignment}: current 150 exceeds max 100 with Delphi's raw Left/Top fill or clamped Right/Bottom remainder");
    Check(canvas.Calls[1].Source == expected,
        $"{alignment}: effect fill follows the same over-max alignment rule");
}

foreach (var (alignment, expectedHp) in new[]
{
    (MagicBallValueAlignment.Left, new BallRect(0, 0, 30, 10)),
    (MagicBallValueAlignment.Right, new BallRect(0, 0, 20, 10))
})
{
    var canvas = new RecordingCanvas();
    var images = new TestImages();
    images.Set(1, new GameTexture(20, 20));
    images.Set(2, new GameTexture(20, 20));
    var ball = new TDxMagicBall(canvas, () => new BallRect(0, 0, 100, 100), () => 0)
    {
        BallType = MagicBallType.HpMp,
        ValueAlignment = alignment,
        OnGetHumAbility = SetOverMaxHp
    };
    ball.OverallSetting.FullHpMp = 1;
    ball.OverallSetting.EffectHpMpStart = 2;
    ball.OverallSetting.EffectImageCount = 1;
    ball.OverallSetting.EffectPlayInterval = 200;
    ball.OverallSetting.OnGetImage = (object sender, ImageType type, ref IGameImages? target) => target = images;

    ball.Paint();

    Check(canvas.Calls.Count == 4, $"{alignment}: combined fill and effect draw through production Paint()");
    Check(canvas.Calls[0].Source == expectedHp && canvas.Calls[2].Source == expectedHp,
        $"{alignment}: combined HP main/effect bars keep Delphi's over-max fill endpoint");
}

Console.WriteLine("Wave12 task 004 DxMagicBall over-max fill checks passed.");

static void SetOverMaxHp(object sender, ref byte job, ref uint level,
    ref uint hp, ref uint maxHp, ref uint mp, ref uint maxMp)
{
    job = 1;
    level = 30;
    hp = 150;
    maxHp = 100;
    mp = 150;
    maxMp = 100;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingCanvas : IMagicBallCanvas
{
    public List<DrawCall> Calls { get; } = [];
    public void Draw(int x, int y, IGameTexture texture) =>
        Calls.Add(new DrawCall(new BallRect(0, 0, texture.Width, texture.Height)));
    public void Draw(int x, int y, BallRect sourceRect, IGameTexture texture) =>
        Calls.Add(new DrawCall(sourceRect));
    public void DrawBlend(int x, int y, BallRect sourceRect, IGameTexture texture) =>
        Calls.Add(new DrawCall(sourceRect));
}

readonly record struct DrawCall(BallRect Source);

sealed class TestImages : IGameImages
{
    private readonly Dictionary<int, IGameTexture> _images = [];
    public IGameTexture? this[int index] => _images.GetValueOrDefault(index);
    public void Set(int index, IGameTexture texture) => _images[index] = texture;
}
