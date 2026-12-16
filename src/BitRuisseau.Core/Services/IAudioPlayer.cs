namespace BitRuisseau.Core.Services;

/// <summary>
/// Abstraction du lecteur audio : l'implémentation WPF (MediaPlayer) vit
/// dans le projet applicatif, les tests utilisent un faux lecteur.
/// </summary>
public interface IAudioPlayer
{
    /// <summary>Vrai tant qu'une piste est en cours de lecture (faux en pause).</summary>
    bool IsPlaying { get; }

    /// <summary>Position de lecture dans la piste en cours.</summary>
    TimeSpan Position { get; }

    /// <summary>Durée totale de la piste en cours ; zéro si inconnue.</summary>
    TimeSpan Duration { get; }

    /// <summary>Charge et lance la lecture du fichier indiqué.</summary>
    void Play(string filePath);

    /// <summary>Met la lecture en cours en pause.</summary>
    void Pause();

    /// <summary>Reprend la lecture en pause.</summary>
    void Resume();

    /// <summary>Arrête la lecture et décharge la piste courante.</summary>
    void Stop();

    /// <summary>Levé quand la piste courante arrive à son terme.</summary>
    event EventHandler? Ended;
}
