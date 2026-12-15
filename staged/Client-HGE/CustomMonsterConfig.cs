using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Values match the byte-sized Delphi enums in Common/Grobal2.pas (-$Z1).</summary>
public enum TMonsterClientActionType : byte
{
    matStand, matWalk, matDefAttack, matStruck, matDie, matStoneRevive,
    matAttack1, matAttack2, matAttack3, matAttack4, matAttack5, matAttack6
}

public enum TCustomDirCount : byte { mdcDir8, mdcDir16 }
public enum TCustomDirCalcType : byte { mdctNone, mdctNormal, mdctCenter }
public enum TCustomDrawOrder : byte { mdoPriorSelf, mdoPriorMagic }
public enum TMonsterDrawOrder2 : byte { mdoSelf_Eff1_Eff2, mdoEff1_Self_Eff2, mdoEff1_Eff2_Self }
public enum TMonsterSoundType : byte
{
    mstNormal, mstDigUP, mstAttack, mstStruck, mstDie,
    mstAttack1, mstAttack2, mstAttack3, mstAttack4, mstAttack5, mstAttack6
}

/// <summary>
/// Field-for-field model of the packed Delphi TClientBaseConfig record. Delphi ShortString[30]
/// values are represented as .NET strings in memory and encoded only at the wire boundary.
/// </summary>
public sealed class TClientBaseConfig
{
    public TCustomDrawMode DrawMode { get; set; }
    public TCustomDrawMode DrawMode2 { get; set; }
    public TMonsterDrawOrder2 DrawOrder { get; set; }
    public bool DieNoCalcDir { get; set; }
    public int HPBgOffsetX { get; set; }
    public int HPBgOffsetY { get; set; }
    public int HPOffsetX { get; set; }
    public int HPOffsetY { get; set; }
    public int HPFile { get; set; }
    public int HPStartIndex { get; set; }
    public int HPTextOffsetX { get; set; }
    public int HPTextOffsetY { get; set; }
    public string[] Sounds { get; } = new string[11];
}

/// <summary>Field-for-field model of packed TMonsterClientAction (20 bytes).</summary>
public sealed class TMonsterClientAction
{
    public TMonsterClientActionType ActionType { get; set; }
    public short ActionFile { get; set; }
    public short StartIndex { get; set; }
    public ushort PlayCount { get; set; }
    public ushort EmptyCount { get; set; }
    public ushort PlayTime { get; set; }
    public short EffectFile { get; set; }
    public short EffectIndex { get; set; }
    public short EffectFile2 { get; set; }
    public short EffectIndex2 { get; set; }
    public bool CalcDir { get; set; }
}

/// <summary>Field-for-field model of packed TClientAttackConfig (93 bytes).</summary>
public sealed class TClientAttackConfig
{
    public short Fly_File { get; set; }
    public short Fly_StartIndex { get; set; }
    public ushort Fly_PlayCount { get; set; }
    public ushort Fly_EmptyCount { get; set; }
    public ushort Fly_PlayTime { get; set; }
    public TCustomDrawMode Fly_DrawMode { get; set; }
    public TCustomDirCount Fly_DirCount { get; set; }
    public bool Fly_CalcDir { get; set; }
    public byte Fly_LightRange { get; set; }
    public short FlyEff_File { get; set; }
    public short FlyEff_StartIndex { get; set; }
    public TCustomDrawMode FlyEff_DrawMode { get; set; }
    public short Self_File { get; set; }
    public short Self_StartIndex { get; set; }
    public ushort Self_PlayCount { get; set; }
    public ushort Self_EmptyCount { get; set; }
    public ushort Self_PlayTime { get; set; }
    public TCustomDrawOrder Self_DrawOrder { get; set; }
    public TCustomDrawMode Self_DrawMode { get; set; }
    public TCustomDirCalcType Self_DirCalcType { get; set; }
    public TCustomDirCount Self_DirCount { get; set; }
    public bool Self_PlayDelayAction { get; set; }
    public byte Self_LightRange { get; set; }
    public short SelfKeep_File { get; set; }
    public short SelfKeep_StartIndex { get; set; }
    public short SelfKeep_StartIndex2 { get; set; }
    public ushort SelfKeep_PlayCount { get; set; }
    public ushort SelfKeep_PlayTime { get; set; }
    public TCustomDrawMode SelfKeep_DrawMode { get; set; }
    public TCustomDrawMode SelfKeep_DrawMode2 { get; set; }
    public TCustomDrawOrder SelfKeep_DrawOrder { get; set; }
    public ushort SelfKeep_KeepTime { get; set; }
    public short Explosion_File { get; set; }
    public short Explosion_StartIndex { get; set; }
    public short Explosion_StartIndex2 { get; set; }
    public ushort Explosion_PlayCount { get; set; }
    public TCustomDrawMode Explosion_DrawMode { get; set; }
    public TCustomDrawMode Explosion_DrawMode2 { get; set; }
    public ushort Explosion_PlayTime { get; set; }
    public bool Explosion_LockDraw { get; set; }
    public byte Explosion_LightRange { get; set; }
    public bool Explosion_KeepPlay { get; set; }
    public ushort Explosion_KeepTime { get; set; }
    public byte Explosion_KeepAttackRange { get; set; }
    public bool Explosion_KeepMultiPlay { get; set; }
    public byte Explosion_KeepAttackInterval { get; set; }
    public byte Explosion_KeepLightRange { get; set; }
    public short Target_File { get; set; }
    public short Target_StartIndex { get; set; }
    public short Target_StartIndex2 { get; set; }
    public ushort Target_PlayCount { get; set; }
    public ushort Target_PlayTime { get; set; }
    public TCustomDrawMode Target_DrawMode { get; set; }
    public TCustomDrawMode Target_DrawMode2 { get; set; }
    public bool Target_MultiPlay { get; set; }
    public bool Target_LockDraw { get; set; }
    public byte Target_LightRange { get; set; }
    public bool Target_KeepPlay { get; set; }
    public ushort Target_KeepTime { get; set; }
    public byte Target_KeepAttackRange { get; set; }
    public bool Target_KeepMultiPlay { get; set; }
    public byte Target_KeepAttackInterval { get; set; }
    public byte Target_KeepLightRange { get; set; }
}

/// <summary>
/// Managed model of the packed TClientCustomMonsterConfig wire record. Exact record size is
/// 1,177 bytes: Word + TClientBaseConfig(377) + 12 actions(20 each) + 6 attacks(93 each).
/// Arrays are zero-based in C# while retaining the Delphi enum-index ordering.
/// </summary>
public sealed class TClientCustomMonsterConfig
{
    public const int PackedSize = 1177;
    public ushort wMonsterAppr { get; set; }
    public TClientBaseConfig BaseConfig { get; set; } = new();
    public TMonsterClientAction[] Actions { get; } = Enumerable.Range(0, 12).Select(_ => new TMonsterClientAction()).ToArray();
    public TClientAttackConfig[] AttackConfigs { get; } = Enumerable.Range(0, 6).Select(_ => new TClientAttackConfig()).ToArray();

    public static TClientCustomMonsterConfig Decode(ReadOnlySpan<byte> data, Encoding legacyEncoding)
    {
        ArgumentNullException.ThrowIfNull(legacyEncoding);
        if (data.Length < PackedSize) throw new ArgumentException($"A packed client monster record requires {PackedSize} bytes.", nameof(data));
        var reader = new PackedReader(data[..PackedSize], legacyEncoding);
        var result = new TClientCustomMonsterConfig { wMonsterAppr = reader.U16() };
        result.BaseConfig = ReadBase(ref reader);
        for (int i = 0; i < result.Actions.Length; i++) result.Actions[i] = ReadAction(ref reader);
        for (int i = 0; i < result.AttackConfigs.Length; i++) result.AttackConfigs[i] = ReadAttack(ref reader);
        reader.AssertEnd(PackedSize);
        return result;
    }

    public byte[] Encode(Encoding legacyEncoding)
    {
        ArgumentNullException.ThrowIfNull(legacyEncoding);
        if (Actions.Length != 12 || AttackConfigs.Length != 6 || BaseConfig.Sounds.Length != 11)
            throw new InvalidOperationException("Packed Delphi array extents must remain 12 actions, 6 attacks, and 11 sounds.");
        var writer = new PackedWriter(PackedSize, legacyEncoding);
        writer.U16(wMonsterAppr);
        WriteBase(writer, BaseConfig);
        foreach (var action in Actions) WriteAction(writer, action);
        foreach (var attack in AttackConfigs) WriteAttack(writer, attack);
        return writer.Finish();
    }

    private static TClientBaseConfig ReadBase(ref PackedReader r)
    {
        var v = new TClientBaseConfig
        {
            DrawMode = (TCustomDrawMode)r.U8(), DrawMode2 = (TCustomDrawMode)r.U8(),
            DrawOrder = (TMonsterDrawOrder2)r.U8(), DieNoCalcDir = r.Bool(),
            HPBgOffsetX = r.I32(), HPBgOffsetY = r.I32(), HPOffsetX = r.I32(), HPOffsetY = r.I32(),
            HPFile = r.I32(), HPStartIndex = r.I32(), HPTextOffsetX = r.I32(), HPTextOffsetY = r.I32()
        };
        for (int i = 0; i < v.Sounds.Length; i++) v.Sounds[i] = r.ShortString30();
        return v;
    }

    private static void WriteBase(PackedWriter w, TClientBaseConfig v)
    {
        w.U8((byte)v.DrawMode); w.U8((byte)v.DrawMode2); w.U8((byte)v.DrawOrder); w.Bool(v.DieNoCalcDir);
        w.I32(v.HPBgOffsetX); w.I32(v.HPBgOffsetY); w.I32(v.HPOffsetX); w.I32(v.HPOffsetY);
        w.I32(v.HPFile); w.I32(v.HPStartIndex); w.I32(v.HPTextOffsetX); w.I32(v.HPTextOffsetY);
        foreach (var sound in v.Sounds) w.ShortString30(sound);
    }

    private static TMonsterClientAction ReadAction(ref PackedReader r) => new()
    {
        ActionType = (TMonsterClientActionType)r.U8(), ActionFile = r.I16(), StartIndex = r.I16(),
        PlayCount = r.U16(), EmptyCount = r.U16(), PlayTime = r.U16(), EffectFile = r.I16(),
        EffectIndex = r.I16(), EffectFile2 = r.I16(), EffectIndex2 = r.I16(), CalcDir = r.Bool()
    };

    private static void WriteAction(PackedWriter w, TMonsterClientAction v)
    {
        w.U8((byte)v.ActionType); w.I16(v.ActionFile); w.I16(v.StartIndex); w.U16(v.PlayCount);
        w.U16(v.EmptyCount); w.U16(v.PlayTime); w.I16(v.EffectFile); w.I16(v.EffectIndex);
        w.I16(v.EffectFile2); w.I16(v.EffectIndex2); w.Bool(v.CalcDir);
    }

    private static TClientAttackConfig ReadAttack(ref PackedReader r) => new()
    {
        Fly_File = r.I16(), Fly_StartIndex = r.I16(), Fly_PlayCount = r.U16(), Fly_EmptyCount = r.U16(),
        Fly_PlayTime = r.U16(), Fly_DrawMode = (TCustomDrawMode)r.U8(), Fly_DirCount = (TCustomDirCount)r.U8(),
        Fly_CalcDir = r.Bool(), Fly_LightRange = r.U8(), FlyEff_File = r.I16(), FlyEff_StartIndex = r.I16(),
        FlyEff_DrawMode = (TCustomDrawMode)r.U8(), Self_File = r.I16(), Self_StartIndex = r.I16(),
        Self_PlayCount = r.U16(), Self_EmptyCount = r.U16(), Self_PlayTime = r.U16(),
        Self_DrawOrder = (TCustomDrawOrder)r.U8(), Self_DrawMode = (TCustomDrawMode)r.U8(),
        Self_DirCalcType = (TCustomDirCalcType)r.U8(), Self_DirCount = (TCustomDirCount)r.U8(),
        Self_PlayDelayAction = r.Bool(), Self_LightRange = r.U8(), SelfKeep_File = r.I16(),
        SelfKeep_StartIndex = r.I16(), SelfKeep_StartIndex2 = r.I16(), SelfKeep_PlayCount = r.U16(),
        SelfKeep_PlayTime = r.U16(), SelfKeep_DrawMode = (TCustomDrawMode)r.U8(),
        SelfKeep_DrawMode2 = (TCustomDrawMode)r.U8(), SelfKeep_DrawOrder = (TCustomDrawOrder)r.U8(),
        SelfKeep_KeepTime = r.U16(), Explosion_File = r.I16(), Explosion_StartIndex = r.I16(),
        Explosion_StartIndex2 = r.I16(), Explosion_PlayCount = r.U16(), Explosion_DrawMode = (TCustomDrawMode)r.U8(),
        Explosion_DrawMode2 = (TCustomDrawMode)r.U8(), Explosion_PlayTime = r.U16(),
        Explosion_LockDraw = r.Bool(), Explosion_LightRange = r.U8(), Explosion_KeepPlay = r.Bool(),
        Explosion_KeepTime = r.U16(), Explosion_KeepAttackRange = r.U8(), Explosion_KeepMultiPlay = r.Bool(),
        Explosion_KeepAttackInterval = r.U8(), Explosion_KeepLightRange = r.U8(), Target_File = r.I16(),
        Target_StartIndex = r.I16(), Target_StartIndex2 = r.I16(), Target_PlayCount = r.U16(), Target_PlayTime = r.U16(),
        Target_DrawMode = (TCustomDrawMode)r.U8(), Target_DrawMode2 = (TCustomDrawMode)r.U8(),
        Target_MultiPlay = r.Bool(), Target_LockDraw = r.Bool(), Target_LightRange = r.U8(),
        Target_KeepPlay = r.Bool(), Target_KeepTime = r.U16(), Target_KeepAttackRange = r.U8(),
        Target_KeepMultiPlay = r.Bool(), Target_KeepAttackInterval = r.U8(), Target_KeepLightRange = r.U8()
    };

    private static void WriteAttack(PackedWriter w, TClientAttackConfig v)
    {
        w.I16(v.Fly_File); w.I16(v.Fly_StartIndex); w.U16(v.Fly_PlayCount); w.U16(v.Fly_EmptyCount); w.U16(v.Fly_PlayTime);
        w.U8((byte)v.Fly_DrawMode); w.U8((byte)v.Fly_DirCount); w.Bool(v.Fly_CalcDir); w.U8(v.Fly_LightRange);
        w.I16(v.FlyEff_File); w.I16(v.FlyEff_StartIndex); w.U8((byte)v.FlyEff_DrawMode);
        w.I16(v.Self_File); w.I16(v.Self_StartIndex); w.U16(v.Self_PlayCount); w.U16(v.Self_EmptyCount); w.U16(v.Self_PlayTime);
        w.U8((byte)v.Self_DrawOrder); w.U8((byte)v.Self_DrawMode); w.U8((byte)v.Self_DirCalcType); w.U8((byte)v.Self_DirCount);
        w.Bool(v.Self_PlayDelayAction); w.U8(v.Self_LightRange);
        w.I16(v.SelfKeep_File); w.I16(v.SelfKeep_StartIndex); w.I16(v.SelfKeep_StartIndex2);
        w.U16(v.SelfKeep_PlayCount); w.U16(v.SelfKeep_PlayTime); w.U8((byte)v.SelfKeep_DrawMode);
        w.U8((byte)v.SelfKeep_DrawMode2); w.U8((byte)v.SelfKeep_DrawOrder); w.U16(v.SelfKeep_KeepTime);
        w.I16(v.Explosion_File); w.I16(v.Explosion_StartIndex); w.I16(v.Explosion_StartIndex2); w.U16(v.Explosion_PlayCount);
        w.U8((byte)v.Explosion_DrawMode); w.U8((byte)v.Explosion_DrawMode2); w.U16(v.Explosion_PlayTime);
        w.Bool(v.Explosion_LockDraw); w.U8(v.Explosion_LightRange); w.Bool(v.Explosion_KeepPlay); w.U16(v.Explosion_KeepTime);
        w.U8(v.Explosion_KeepAttackRange); w.Bool(v.Explosion_KeepMultiPlay); w.U8(v.Explosion_KeepAttackInterval); w.U8(v.Explosion_KeepLightRange);
        w.I16(v.Target_File); w.I16(v.Target_StartIndex); w.I16(v.Target_StartIndex2); w.U16(v.Target_PlayCount); w.U16(v.Target_PlayTime);
        w.U8((byte)v.Target_DrawMode); w.U8((byte)v.Target_DrawMode2); w.Bool(v.Target_MultiPlay); w.Bool(v.Target_LockDraw);
        w.U8(v.Target_LightRange); w.Bool(v.Target_KeepPlay); w.U16(v.Target_KeepTime); w.U8(v.Target_KeepAttackRange);
        w.Bool(v.Target_KeepMultiPlay); w.U8(v.Target_KeepAttackInterval); w.U8(v.Target_KeepLightRange);
    }

    private ref struct PackedReader
    {
        private ReadOnlySpan<byte> _data; private readonly Encoding _encoding; private int _offset;
        public PackedReader(ReadOnlySpan<byte> data, Encoding encoding) { _data = data; _encoding = encoding; _offset = 0; }
        private ReadOnlySpan<byte> Take(int count) { if (count < 0 || count > _data.Length - _offset) throw new ArgumentException("Truncated packed record."); var s = _data.Slice(_offset, count); _offset += count; return s; }
        public byte U8() => Take(1)[0];
        public bool Bool() => U8() != 0;
        public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
        public short I16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));
        public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
        public string ShortString30() { var b = Take(31); int n = Math.Min(b[0], (byte)30); return _encoding.GetString(b.Slice(1, n)); }
        public void AssertEnd(int size) { if (_offset != size) throw new InvalidOperationException($"Packed-layout cursor {_offset} != expected {size}."); }
    }

    private sealed class PackedWriter
    {
        private readonly byte[] _data; private readonly Encoding _encoding; private int _offset;
        public PackedWriter(int size, Encoding encoding) { _data = new byte[size]; _encoding = encoding; }
        private Span<byte> Take(int count) { if (count < 0 || count > _data.Length - _offset) throw new InvalidOperationException("Packed record writer overflow."); var s = _data.AsSpan(_offset, count); _offset += count; return s; }
        public void U8(byte v) => Take(1)[0] = v;
        public void Bool(bool v) => U8(v ? (byte)1 : (byte)0);
        public void U16(ushort v) => BinaryPrimitives.WriteUInt16LittleEndian(Take(2), v);
        public void I16(short v) => BinaryPrimitives.WriteInt16LittleEndian(Take(2), v);
        public void I32(int v) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), v);
        public void ShortString30(string? value) { var dst = Take(31); if (string.IsNullOrEmpty(value)) return; byte[] bytes = _encoding.GetBytes(value); int n = Math.Min(bytes.Length, 30); dst[0] = (byte)n; bytes.AsSpan(0, n).CopyTo(dst[1..]); }
        public byte[] Finish() { if (_offset != _data.Length) throw new InvalidOperationException($"Packed-layout cursor {_offset} != expected {_data.Length}."); return _data; }
    }
}
