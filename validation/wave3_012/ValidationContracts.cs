namespace GameOfGeeM2.CSharp.ClientHge.Engine
{

public enum TMagicType { mtNone, mtFly, mtTarget, mtExplosion }

public static class ClientActorConstants { public const int UnitX = 48, UnitY = 32; }

public sealed class TTexture { public TTexture(string id) => Id = id; public string Id { get; } }

public class TActor
{
    public int m_nCurrX, m_nCurrY, m_nRx, m_nRy, m_nShiftX, m_nShiftY, m_nMagicExplosionSound;
    public bool m_boDeath;
}

public class TGameImages
{
    public readonly List<(int Index, bool Gray)> Requests = new();
    public TTexture? GetCachedImage(int index, ref int x, ref int y)
    {
        Requests.Add((index, false)); x = index + 2; y = index + 3;
        return new TTexture("normal:" + index);
    }
    public TTexture? GetCachedGrayImage(int index, ref int x, ref int y)
    {
        Requests.Add((index, true)); x = index + 4; y = index + 5;
        return new TTexture("gray:" + index);
    }
}

public interface IActorCanvas
{
    void Draw(int x, int y, TTexture texture);
    void DrawBlend(int x, int y, TTexture texture);
}

public interface IActorScene
{
    void ScreenXYFromMapXY(int x, int y, out int screenX, out int screenY);
}
}

namespace GameOfGeeM2.CSharp.ClientHge
{

public static class ClFunc
{
    public static int GetFlyDirection16(int sx, int sy, int tx, int ty)
    {
        double x = tx - sx, y = ty - sy;
        if (x == 0) return y < 0 ? 0 : 8;
        if (y == 0) return x < 0 ? 12 : 4;
        if (x > 0 && y < 0) return -y > x * 4 ? 0 : -y > x * 1.4 ? 1 : -y > x / 1.9 ? 2 : -y > x / 4 ? 3 : 4;
        if (x > 0 && y > 0) return y > x * 4 ? 8 : y > x * 1.4 ? 7 : y > x / 1.9 ? 6 : y > x / 4 ? 5 : 4;
        if (x < 0 && y > 0) return y > -x * 4 ? 8 : y > -x * 1.4 ? 9 : y > -x / 1.9 ? 10 : y > -x / 4 ? 11 : 12;
        return -y > -x * 4 ? 0 : -y > -x * 1.4 ? 15 : -y > -x / 1.9 ? 14 : -y > -x / 4 ? 13 : 12;
    }
}
}
