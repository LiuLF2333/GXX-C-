namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Managed projection of Client-HGE/ClientBuff.pas. The Delphi unit only declares
/// these two mutable layout/position values; it contains no timer or update logic.
/// Delphi zero-initializes newly allocated class fields, as does this C# type.
/// </summary>
public sealed class TClientBuffList
{
    public int m_nButtonTop;
    public int m_nClientBuffTop;
}
