using System.Windows.Media;
using BitRuisseau.Core.Services;

namespace BitRuisseau.Services;

/// <summary>
/// Lecteur audio réel de l'application, adossé au MediaPlayer de WPF.
/// Un fichier illisible ou introuvable n'est jamais bloquant : la lecture
/// s'arrête simplement (la liste, elle, reste affichée).
/// </summary>
public class WpfAudioPlayer : IAudioPlayer
{
    private readonly MediaPlayer _player = new();
    private string? _currentPath;

    public event EventHandler? Ended;

    public bool IsPlaying { get; private set; }

    public TimeSpan Position => _player.Position;

    public TimeSpan Duration => _player.NaturalDuration.HasTimeSpan
        ? _player.NaturalDuration.TimeSpan
        : TimeSpan.Zero;

    public WpfAudioPlayer()
    {
        _player.MediaEnded += (_, _) =>
        {
            IsPlaying = false;
            Ended?.Invoke(this, EventArgs.Empty);
        };
        _player.MediaFailed += (_, _) => IsPlaying = false;
    }

    public void Play(string filePath)
    {
        _currentPath = filePath;
        _player.Open(new Uri(filePath));
        _player.Play();
        IsPlaying = true;
    }

    public void Pause()
    {
        _player.Pause();
        IsPlaying = false;
    }

    public void Resume()
    {
        if (_currentPath is null)
        {
            return;
        }

        _player.Play();
        IsPlaying = true;
    }

    public void Stop()
    {
        _player.Stop();
        _player.Close();
        _currentPath = null;
        IsPlaying = false;
    }
}
