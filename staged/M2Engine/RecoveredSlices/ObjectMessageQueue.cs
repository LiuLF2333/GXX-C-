using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Managed projection of Delphi TSendMessage.</summary>
public sealed record ObjectProcessMessage(
    ushort Ident,
    nint WParam,
    nint Param1,
    nint Param2,
    nint Param3,
    object? BaseObject,
    uint TimeTick,
    uint DeliveryTime,
    bool LateDelivery,
    byte[] Payload)
{
    public int PayloadLength => Payload.Length;
}

/// <summary>
/// Queue and replacement policy used by TBaseObject.SendMsg/SendDelayMsg and
/// the SendUpdate* helpers. Socket framing is deliberately outside this type.
/// </summary>
public sealed class ObjectMessageQueue
{
    private readonly object _gate = new();
    private readonly List<ObjectProcessMessage> _messages = new();
    private readonly Func<uint> _tick;
    private readonly Encoding _encoding;

    public ObjectMessageQueue(Func<uint>? tick = null, Encoding? encoding = null)
    {
        _tick = tick ?? (() => unchecked((uint)Environment.TickCount64));
        // TBaseObject stores AnsiString bytes in the process-message buffer.
        // The implicit Delphi encoding is the Windows ACP; modern .NET's
        // Encoding.Default is UTF-8 on current runtimes and would change the
        // BuffLen/byte payload for legacy Chinese text.
        _encoding = encoding ?? M2MessageEncoding.Default;
    }

    public bool IsOffline { get; set; }
    public bool IsDummyObject { get; set; }
    public bool IsGhost { get; set; }
    public Func<ushort, bool>? ForceSendWhenOffline { get; set; }
    public int Count { get { lock (_gate) return _messages.Count; } }

    public IReadOnlyList<ObjectProcessMessage> Snapshot()
    {
        lock (_gate) return _messages.ToArray();
    }

    public bool Send(object? baseObject, int ident, nint wParam, nint param1,
        nint param2, nint param3, string? text = null, uint delay = 0)
        => SendCore(baseObject, ident, wParam, param1, param2, param3, text, delay, lateDelivery: delay != 0);

    private bool SendDelayed(object? baseObject, int ident, nint wParam, nint param1,
        nint param2, nint param3, string? text, uint delay)
        => SendCore(baseObject, ident, wParam, param1, param2, param3, text, delay, lateDelivery: true);

    private bool SendCore(object? baseObject, int ident, nint wParam, nint param1,
        nint param2, nint param3, string? text, uint delay, bool lateDelivery)
    {
        ushort id = unchecked((ushort)ident);
        if ((IsOffline || IsDummyObject) && !(ForceSendWhenOffline?.Invoke(id) ?? false)) return false;
        lock (_gate)
        {
            if (IsGhost) return false;
            uint now = _tick();
            _messages.Add(new ObjectProcessMessage(id, wParam, param1, param2, param3,
                baseObject, now, unchecked(now + delay), lateDelivery, Encode(text)));
            return true;
        }
    }

    public bool SendUpdateDelay(object? baseObject, int ident, nint wParam, nint param1,
        nint param2, nint param3, string? text, uint delay)
    {
        Remove(m => m.Ident == unchecked((ushort)ident) && m.Param1 == param1);
        // Delphi always calls SendDelayMsg here, including a zero delay; the
        // late-delivery flag remains set even when DeliveryTime == TimeTick.
        return SendDelayed(baseObject, ident, wParam, param1, param2, param3, text, delay);
    }

    public bool SendUpdate(object? baseObject, int ident, nint wParam, nint param1,
        nint param2, nint param3, string? text, Func<ushort, uint>? maxDelay = null)
    {
        ushort id = unchecked((ushort)ident);
        bool hadLate = false;
        uint elapsed = 0;
        lock (_gate)
        {
            uint now = _tick();
            for (int i = _messages.Count - 1; i >= 0; i--)
            {
                var message = _messages[i];
                if (message.Ident != id) continue;
                if (message.LateDelivery)
                {
                    hadLate = true;
                    uint age = unchecked(now - message.DeliveryTime);
                    if (age > elapsed) elapsed = age;
                }
                _messages.RemoveAt(i);
            }
        }
        if (!hadLate) return Send(baseObject, id, wParam, param1, param2, param3, text);
        uint cap = maxDelay?.Invoke(id) ?? 0;
        return SendDelayed(baseObject, id, wParam, param1, param2, param3, text, Math.Min(elapsed, cap));
    }

    public bool SendUpdateBaseObject(object? baseObject, int ident, nint wParam, nint param1,
        nint param2, nint param3, string? text, Func<ushort, uint>? maxDelay = null)
    {
        ushort id = unchecked((ushort)ident);
        bool hadLate = false;
        lock (_gate)
        {
            for (int i = _messages.Count - 1; i >= 0; i--)
            {
                var m = _messages[i];
                if (m.Ident != id || !ReferenceEquals(m.BaseObject, baseObject)) continue;
                hadLate |= m.LateDelivery;
                _messages.RemoveAt(i);
            }
        }
        // Delphi sends immediately when no late message was replaced, but uses
        // SendDelayMsg(..., 0) when a late message existed. Preserve that flag.
        return hadLate
            ? SendDelayed(baseObject, id, wParam, param1, param2, param3, text, 0)
            : Send(baseObject, id, wParam, param1, param2, param3, text);
    }

    /// <summary>Removes a message by identity and returns the number removed.</summary>
    public int Remove(Predicate<ObjectProcessMessage> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        lock (_gate)
        {
            int removed = 0;
            for (int i = _messages.Count - 1; i >= 0; i--)
                if (predicate(_messages[i])) { _messages.RemoveAt(i); removed++; }
            return removed;
        }
    }

    /// <summary>Returns and removes the first due message, preserving queue order.</summary>
    public bool TryDequeue(out ObjectProcessMessage message, Func<ObjectProcessMessage, bool>? due = null)
    {
        lock (_gate)
        {
            uint now = _tick();
            for (int i = 0; i < _messages.Count; i++)
            {
                var candidate = _messages[i];
                // TBaseObject.GetMessage uses the source's direct unsigned
                // comparison (MyGetTickCount < dwDeliveryTime), rather than a
                // wrap-aware tick helper. Preserve that observable boundary.
                if (candidate.LateDelivery && now < candidate.DeliveryTime) continue;
                if (due is not null && !due(candidate)) continue;
                _messages.RemoveAt(i);
                message = candidate;
                return true;
            }
        }
        message = default!;
        return false;
    }

    private byte[] Encode(string? text) => string.IsNullOrEmpty(text) ? Array.Empty<byte>() : _encoding.GetBytes(text);
}
