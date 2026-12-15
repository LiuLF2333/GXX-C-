using System;
using GameOfGeeM2.CSharp.ClientHge.Engine;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Explicit host boundary for the audio calls made by <see cref="TActor"/>.
/// The Delphi client routes indexed, named, and global sound requests through
/// different helpers; keeping three delegates preserves that distinction while
/// allowing a platform host (SoundUtil/BASS, tests, or another renderer) to be
/// injected without coupling the actor core to native audio libraries.
/// </summary>
public sealed class ClientActorAudioAdapter : IActorAudio
{
    private readonly Action<int>? _playIndexed;
    private readonly Action<string?>? _playNamed;
    private readonly Action<int>? _playGlobal;

    public ClientActorAudioAdapter(
        Action<int>? playIndexed = null,
        Action<string?>? playNamed = null,
        Action<int>? playGlobal = null)
    {
        _playIndexed = playIndexed;
        _playNamed = playNamed;
        _playGlobal = playGlobal;
    }

    public bool IsFullyBound => _playIndexed is not null && _playNamed is not null && _playGlobal is not null;

    public void PlaySound(int soundId) => Invoke(_playIndexed, soundId, nameof(PlaySound));

    public void PlaySound(string? configuredSound) => Invoke(_playNamed, configuredSound, nameof(PlaySound));

    public void PlaySoundGlobal(int soundId) => Invoke(_playGlobal, soundId, nameof(PlaySoundGlobal));

    private static void Invoke<T>(Action<T>? action, T value, string operation)
    {
        if (action is null)
            throw new InvalidOperationException($"Client actor audio host is not bound for {operation}.");
        action(value);
    }
}
