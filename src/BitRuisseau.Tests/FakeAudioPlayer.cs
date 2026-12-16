using BitRuisseau.Core.Services;

namespace BitRuisseau.Tests;

/// <summary>
/// Faux lecteur audio : enregistre les appels et permet de lever « Ended »
/// à la main pour simuler une fin de piste. Aucun fichier réel n'est joué.
/// </summary>
public class FakeAudioPlayer : IAudioPlayer
{
    /// <summary>Chemins passés à Play, dans l'ordre.</summary>
    public List<string> PlayedPaths { get; } = new();

    /// <summary>Nombre d'appels à Pause, Resume et Stop.</summary>
    public int PauseCalls { get; private set; }
    public int ResumeCalls { get; private set; }
    public int StopCalls { get; private set; }

    public bool IsPlaying { get; private set; }

    /// <summary>Position et durée simulées, pilotées par les tests.</summary>
    public TimeSpan Position { get; set; }

    public TimeSpan Duration { get; set; }

    public event EventHandler? Ended;

    public void Play(string filePath)
    {
        PlayedPaths.Add(filePath);
        IsPlaying = true;
    }

    public void Pause()
    {
        PauseCalls++;
        IsPlaying = false;
    }

    public void Resume()
    {
        ResumeCalls++;
        IsPlaying = true;
    }

    public void Stop()
    {
        StopCalls++;
        IsPlaying = false;
    }

    /// <summary>Simule la fin naturelle de la piste en cours.</summary>
    public void RaiseEnded() => Ended?.Invoke(this, EventArgs.Empty);
}
