namespace GameOfGeeM2.CSharp.ClientHge.Engine;

public interface IActorAudio
{
    void PlaySound(int soundId);
    void PlaySound(string? configuredSound);
    void PlaySoundGlobal(int soundId);
}
