using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// The client actor unit is a 732 KB VCL/HGE actor hierarchy. This file ports
/// its independently usable floating health-number subsystem; actor movement,
/// network-message handling, sprite composition, and DirectX rendering remain
/// dependent on the not-yet-migrated client runtime.
/// </summary>
public enum HealthNumberType
{
    Hp,
    Mp,
    Green,
    Miss,
    TextHp,
    BlastHp,
    FatalBlow1,
    FatalBlow2,
    FatalBlow3,
    FatalBlow4
}

/// <summary>Animation policy for a floating number, matching Delphi TNumberDrawStyle.</summary>
public enum HealthNumberDrawStyle
{
    Normal,
    FastExit,
    MovingFadeOut,
    StayFadeOut
}

/// <summary>Mutable counterpart of the Delphi THealthNumber record.</summary>
public sealed class HealthNumber
{
    public string Text { get; internal set; } = string.Empty;
    public int Number { get; internal set; }
    public int OffsetX { get; internal set; }
    public int OffsetY { get; internal set; }
    public int BaseOffsetX { get; internal set; }
    public int BaseOffsetY { get; internal set; }
    public int Width { get; internal set; }
    public int Height { get; internal set; }
    public uint LastUpdateTick { get; internal set; }
    public uint StartTick { get; internal set; }
    public int ResourceId { get; internal set; }
    public int ResourceStartIndex { get; internal set; }
    public HealthNumberType Type { get; internal set; }
    public HealthNumberDrawStyle DrawStyle { get; internal set; }
    public byte Alpha { get; internal set; }
    public List<int> ImageIndexes { get; } = new();

    internal void ClearVisual()
    {
        Width = 0;
        ImageIndexes.Clear();
        Text = string.Empty;
    }

    internal void ClearSurfaces()
    {
        Width = 0;
        Height = 0;
        ImageIndexes.Clear();
    }

    internal HealthNumberSnapshot Snapshot() => new(
        Text, Number, OffsetX, OffsetY, Width, Height, LastUpdateTick, StartTick,
        ResourceId, ResourceStartIndex, Type, DrawStyle, Alpha, ImageIndexes.ToArray());
}

public sealed record HealthNumberSnapshot(
    string Text,
    int Number,
    int OffsetX,
    int OffsetY,
    int Width,
    int Height,
    uint LastUpdateTick,
    uint StartTick,
    int ResourceId,
    int ResourceStartIndex,
    HealthNumberType Type,
    HealthNumberDrawStyle DrawStyle,
    byte Alpha,
    IReadOnlyList<int> ImageIndexes);

/// <summary>
/// Thread-safe floating-number ring from TActor. Texture lookup and drawing are
/// deliberately left to the host's GameImages/HGE renderer. Time values use
/// unchecked 32-bit subtraction to retain timeGetTime wraparound behavior.
/// </summary>
public sealed class HealthNumberPool
{
    public const int Capacity = 65;
    private static readonly int[] Starts = { 0, 1, 2, 3, 4, 14, 24, 34, 44, 54 };
    private static readonly int[] Counts = { 1, 1, 1, 1, 10, 10, 10, 10, 10, 10 };

    private readonly object _sync = new();
    private readonly HealthNumber[] _items = Enumerable.Range(0, Capacity).Select(_ => new HealthNumber()).ToArray();
    private readonly int[] _next = new int[10];
    private bool _visible;

    public bool Visible
    {
        get { lock (_sync) return _visible; }
    }

    public IReadOnlyList<HealthNumberSnapshot> Snapshot()
    {
        lock (_sync) return _items.Select(item => item.Snapshot()).ToArray();
    }

    /// <summary>
    /// Adds a number using the source's feature/config gates. The miss slot is
    /// always accepted, before the ordinary nonzero/show-number checks.
    /// </summary>
    public bool Add(
        HealthNumberType type,
        int number,
        int resourceId,
        int resourceStartIndex,
        HealthNumberDrawStyle drawStyle,
        int baseOffsetX,
        int baseOffsetY,
        uint tick,
        bool pluginEnabled,
        bool clientShowMoveLabel,
        bool userShowMoveLabel)
    {
        ValidateType(type);
        lock (_sync)
        {
            if (type == HealthNumberType.Miss)
            {
                var miss = _items[(int)HealthNumberType.Miss];
                miss.Type = type;
                miss.Number = 0;
                miss.Text = MagnitudeText(number);
                miss.OffsetX = 0;
                miss.OffsetY = 0;
                miss.BaseOffsetX = 0;
                miss.BaseOffsetY = 0;
                miss.Width = 0;
                miss.Height = 0;
                miss.ResourceId = resourceId;
                miss.ResourceStartIndex = resourceStartIndex;
                miss.StartTick = tick;
                miss.DrawStyle = drawStyle;
                miss.Alpha = 255;
                miss.ImageIndexes.Clear();
                return true;
            }

            if (number == 0 || !pluginEnabled || !clientShowMoveLabel || !userShowMoveLabel)
                return false;

            var healthNumber = IsGrouped(type) ? NextFromGroup(type, baseOffsetX, baseOffsetY) : _items[(int)type];
            healthNumber.Number = number;
            healthNumber.Type = type;
            healthNumber.DrawStyle = drawStyle;
            healthNumber.Alpha = 255;
            healthNumber.ResourceId = resourceId;
            healthNumber.ResourceStartIndex = resourceStartIndex;
            healthNumber.Text = MagnitudeText(number);
            healthNumber.OffsetX = baseOffsetX;
            healthNumber.OffsetY = baseOffsetY;
            healthNumber.BaseOffsetX = baseOffsetX;
            healthNumber.BaseOffsetY = baseOffsetY;
            healthNumber.Width = 0;
            healthNumber.Height = 0;
            healthNumber.ImageIndexes.Clear();

            // AddHealthNumber clears a stale miss image at the same time.
            _items[(int)HealthNumberType.Miss].ClearVisual();
            return true;
        }
    }

    /// <summary>
    /// Adds a cache-resolved glyph index while the renderer prepares textures.
    /// This keeps texture ownership outside the actor model while retaining the
    /// original lazy width/height accumulation used by LoadHealthNumber.
    /// </summary>
    public void AddGlyph(int slot, int imageIndex, int width, int height)
    {
        if ((uint)slot >= Capacity) throw new ArgumentOutOfRangeException(nameof(slot));
        if (width < 0 || height < 0) throw new ArgumentOutOfRangeException(nameof(width));
        lock (_sync)
        {
            var item = _items[slot];
            item.ImageIndexes.Add(imageIndex);
            item.Width = checked(item.Width + width);
            item.Height = Math.Max(item.Height, height);
        }
    }

    /// <summary>
    /// Advances animation by one source update interval. Returns true when the
    /// host should refresh cached text/image surfaces.
    /// </summary>
    public bool Update(uint tick, uint moveSpeed, int baseOffsetY, bool enabled, bool canvasActive = true, bool canvasInitialized = true)
    {
        if (!canvasActive || !canvasInitialized) return false;
        lock (_sync)
        {
            bool shouldShow = enabled;
            bool shouldReload = false;
            if (shouldShow)
            {
                foreach (var item in _items)
                {
                    if (item.Text.Length == 0) continue;
                    if (unchecked(tick - item.LastUpdateTick) >= moveSpeed)
                    {
                        item.LastUpdateTick = tick;
                        switch (item.DrawStyle)
                        {
                            case HealthNumberDrawStyle.Normal:
                                item.OffsetX++;
                                item.OffsetY--;
                                if (Math.Abs((long)item.OffsetY - baseOffsetY) >= 50) item.ClearVisual();
                                break;
                            case HealthNumberDrawStyle.FastExit:
                                item.OffsetY--;
                                if (Math.Abs((long)item.OffsetY) >= 20) item.ClearVisual();
                                break;
                            case HealthNumberDrawStyle.MovingFadeOut:
                                item.OffsetX += 2;
                                item.OffsetY -= 2;
                                item.Alpha = (byte)Math.Max(0, 255 - Math.Abs((long)item.OffsetX - item.BaseOffsetX) * 3);
                                if (Math.Abs((long)item.OffsetY - baseOffsetY) >= 50) item.ClearVisual();
                                break;
                            case HealthNumberDrawStyle.StayFadeOut:
                                if (Math.Abs((long)item.OffsetY - baseOffsetY) >= 30)
                                {
                                    item.Alpha = item.Alpha >= 24 ? (byte)(item.Alpha - 24) : (byte)0;
                                    if (item.Alpha <= 24) item.ClearVisual();
                                }
                                else
                                {
                                    item.OffsetX++;
                                    item.OffsetY--;
                                }
                                break;
                            default:
                                item.OffsetX += 2;
                                item.OffsetY -= 2;
                                if (Math.Abs((long)item.OffsetY - baseOffsetY) >= 50) item.ClearVisual();
                                break;
                        }
                    }

                    if (item.Width <= 0) shouldReload = true;
                }
            }
            else
            {
                // TActor.ShowHealthNumber drops cached image geometry while the
                // option is off, but leaves each active number's text/timer.
                foreach (var item in _items) item.ClearSurfaces();
            }

            bool wasVisible = _visible;
            _visible = shouldShow;
            // Delphi requests a reload when transitioning from hidden to shown,
            // but not when hiding (ShowHealthNumber clears width/index state).
            return shouldReload || (!wasVisible && shouldShow);
        }
    }

    public void ClearAll()
    {
        lock (_sync)
        {
            foreach (var item in _items) item.ClearVisual();
        }
    }

    private HealthNumber NextFromGroup(HealthNumberType type, int baseOffsetX, int baseOffsetY)
    {
        var group = (int)type;
        var start = Starts[group];
        var count = Counts[group];
        var index = _next[group];
        if (start + index >= _items.Length)
        {
            _next[group] = 0;
            index = 0;
        }

        var selected = _items[start + index];
        selected.OffsetX = baseOffsetX;
        selected.OffsetY = baseOffsetY;

        // The source fans adjacent active numbers diagonally to avoid overlap.
        var active = new List<HealthNumber> { selected };
        for (int i = index - 1; i >= 0; i--)
            if (_items[start + i].Text.Length > 0) active.Add(_items[start + i]);
        for (int i = count - 1; i >= index + 1; i--)
            if (_items[start + i].Text.Length > 0) active.Add(_items[start + i]);

        int minimumOffset = 40 / active.Count;
        if ((minimumOffset & 1) != 0) minimumOffset++;
        if (active.Count >= 2 && active[0].OffsetY - active[1].OffsetY < minimumOffset)
        {
            for (int i = 1; i < active.Count; i++)
            {
                if (active[i].OffsetX - active[i - 1].OffsetX < minimumOffset)
                {
                    active[i].OffsetX += minimumOffset;
                    active[i].OffsetY -= minimumOffset;
                }
            }
        }

        _next[group] = (index + 1) % count;
        return selected;
    }

    private static bool IsGrouped(HealthNumberType type) =>
        type is HealthNumberType.TextHp or HealthNumberType.BlastHp or
            HealthNumberType.FatalBlow1 or HealthNumberType.FatalBlow2 or
            HealthNumberType.FatalBlow3 or HealthNumberType.FatalBlow4;

    private static string MagnitudeText(int value) => Math.Abs((long)value).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static void ValidateType(HealthNumberType type)
    {
        if ((uint)type >= Starts.Length) throw new ArgumentOutOfRangeException(nameof(type));
    }

}
