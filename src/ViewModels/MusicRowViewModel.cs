using BitRuisseau.Core.Models;

namespace BitRuisseau.ViewModels;

/// <summary>
/// Ligne de la liste des musiques : enveloppe le MusicItem et porte l'état
/// d'affichage propre à la ligne (surlignage de la piste en lecture).
/// </summary>
public class MusicRowViewModel : ViewModelBase
{
    private bool _isCurrent;

    public MusicRowViewModel(MusicItem music)
    {
        Music = music;
    }

    /// <summary>Musique affichée par cette ligne.</summary>
    public MusicItem Music { get; }

    /// <summary>Vrai si cette ligne correspond à la musique en cours de lecture.</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set
        {
            if (_isCurrent == value)
            {
                return;
            }

            _isCurrent = value;
            OnPropertyChanged();
        }
    }
}
