using System.Collections.ObjectModel;
using System.Windows.Input;
using BitRuisseau.Commands;
using BitRuisseau.Core;
using BitRuisseau.Core.Models;
using BitRuisseau.Core.Services;
using BitRuisseau.Services;

namespace BitRuisseau.ViewModels;

/// <summary>
/// ViewModel de la fenêtre principale : liste les musiques des dossiers
/// configurés sur la page d'accueil, orchestre l'action du menu « Fichier »
/// et les contrôles de lecture (précédent, lecture/pause, suivant) avec
/// suivi de la piste en cours et de sa progression.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly FolderRepository _folderRepository;
    private readonly MusicLibrary _musicLibrary;
    private readonly IAudioPlayer _audioPlayer;

    /// <summary>Indice de la musique en cours dans Musics ; -1 si aucune.</summary>
    private int _currentIndex = -1;

    public MainViewModel(FolderRepository folderRepository, MusicLibrary? musicLibrary = null, IAudioPlayer? audioPlayer = null)
    {
        _folderRepository = folderRepository;
        _musicLibrary = musicLibrary ?? new MusicLibrary(new TagLibMetadataReader());
        _audioPlayer = audioPlayer ?? new WpfAudioPlayer();

        Musics = new ObservableCollection<MusicRowViewModel>();
        OpenFoldersDialogCommand = new RelayCommand(_ => OpenFoldersDialog());
        OpenP2PDialogCommand = new RelayCommand(_ => P2PDialogRequested?.Invoke(this, EventArgs.Empty));
        PlayPauseCommand = new RelayCommand(_ => PlayPause(), _ => Musics.Count > 0);
        NextCommand = new RelayCommand(_ => PlayNext(), _ => Musics.Count > 0);
        PreviousCommand = new RelayCommand(_ => PlayPrevious(), _ => Musics.Count > 0);
        PlayMusicCommand = new RelayCommand(parameter => PlayMusic(ExtractMusic(parameter)),
                                            parameter => ExtractMusic(parameter) is not null);

        // Fin de piste : on enchaîne automatiquement sur la suivante.
        _audioPlayer.Ended += (_, _) => PlayNext();

        // Chargement initial : dossiers persistés -> scan -> page d'accueil.
        _folderRepository.Load();
        RefreshLibrary();
    }

    /// <summary>Lignes de musiques affichées sur la page d'accueil, triées par titre.</summary>
    public ObservableCollection<MusicRowViewModel> Musics { get; }

    /// <summary>Vrai tant qu'aucune musique n'est à afficher (état vide de l'accueil).</summary>
    public bool HasNoMusics => Musics.Count == 0;

    /// <summary>Chemins des dossiers répertoriés, pour la surveillance du disque.</summary>
    public IReadOnlyList<string> FolderPaths =>
        _folderRepository.Folders.Select(folder => folder.FullPath).ToList();

    /// <summary>Musique en cours de lecture ; null si aucune ou liste vide.</summary>
    public MusicItem? CurrentMusic => RowAt(_currentIndex)?.Music;

    /// <summary>Glyphe du bouton lecture/pause : pause si en lecture, sinon lecture.</summary>
    public string PlayPauseGlyph => _audioPlayer.IsPlaying ? "\uE769" : "\uE768";

    /// <summary>Ligne « Titre — Artiste » affichée au-dessus de la barre de progression.</summary>
    public string CurrentTrackText
    {
        get
        {
            MusicItem? music = CurrentMusic;
            if (music is null)
            {
                return string.Empty;
            }

            return string.IsNullOrEmpty(music.Artist) ? music.Title : $"{music.Title} — {music.Artist}";
        }
    }

    /// <summary>Position de lecture dans la piste en cours.</summary>
    public TimeSpan Position => _audioPlayer.Position;

    /// <summary>Durée de référence de la piste en cours (lecteur, sinon métadonnées).</summary>
    public TimeSpan PlaybackDuration
    {
        get
        {
            TimeSpan playerDuration = _audioPlayer.Duration;
            return playerDuration > TimeSpan.Zero ? playerDuration : CurrentMusic?.Duration ?? TimeSpan.Zero;
        }
    }

    /// <summary>Avancement de la lecture, entre 0 et 1 ; 0 si la durée est inconnue.</summary>
    public double PositionRatio
    {
        get
        {
            TimeSpan duration = PlaybackDuration;
            return duration > TimeSpan.Zero ? Math.Clamp(Position / duration, 0, 1) : 0;
        }
    }

    /// <summary>Temps affiché « 1:23 / 3:45 » au-dessus de la barre de progression.</summary>
    public string PlaybackTimeText => $"{MusicFormatting.Duration(Position)} / {MusicFormatting.Duration(PlaybackDuration)}";

    /// <summary>Ouvre le menu « Fichier » et son option d'accès aux dossiers de musique.</summary>
    public ICommand OpenFoldersDialogCommand { get; }

    public ICommand OpenP2PDialogCommand { get; }

    public ICommand PlayPauseCommand { get; }

    public ICommand NextCommand { get; }

    public ICommand PreviousCommand { get; }

    /// <summary>Lance une musique précise (double-clic sur une ligne de la liste).</summary>
    public ICommand PlayMusicCommand { get; }

    /// <summary>
    /// Levé quand l'utilisateur demande l'ouverture du pop-up des dossiers.
    /// La vue principale (seule à connaître WPF côté affichage) l'intercepte
    /// pour instancier et afficher la fenêtre correspondante.
    /// </summary>
    public event EventHandler<MusicFoldersViewModel>? FoldersDialogRequested;

    /// <summary>Levé pour ouvrir la fenêtre de partage P2P.</summary>
    public event EventHandler? P2PDialogRequested;

    /// <summary>
    /// Recalcule l'affichage de la progression depuis l'état du lecteur.
    /// La vue l'appelle à intervalle régulier (minuteur d'interface).
    /// </summary>
    public void UpdateProgress()
    {
        OnPropertyChanged(nameof(Position));
        OnPropertyChanged(nameof(PositionRatio));
        OnPropertyChanged(nameof(PlaybackTimeText));
        OnPropertyChanged(nameof(PlaybackDuration));
    }

    /// <summary>
    /// Recharge la liste affichée : dossiers répertoriés -> scan des fichiers
    /// audio -> tri par titre. Appelée au démarrage, à la fermeture du pop-up
    /// des dossiers et quand le disque change (fichier supprimé dans
    /// l'explorateur, par exemple). La lecture en cours est conservée si son
    /// fichier existe toujours ; elle n'est arrêtée que s'il a disparu.
    /// </summary>
    public void RefreshLibrary()
    {
        string? currentPath = CurrentMusic?.FilePath;

        Musics.Clear();
        foreach (MusicItem music in _musicLibrary.Scan(_folderRepository.Folders.Select(folder => folder.FullPath)))
        {
            Musics.Add(new MusicRowViewModel(music));
        }

        // La musique en cours reste en place si son fichier existe toujours
        // (le lecteur n'est pas touché : la lecture ne s'interrompt pas).
        int preservedIndex = currentPath is null ? -1 : IndexOfPath(currentPath);
        if (preservedIndex >= 0)
        {
            _currentIndex = preservedIndex;
            Musics[preservedIndex].IsCurrent = true;
        }
        else
        {
            _currentIndex = -1;
            _audioPlayer.Stop();
        }

        OnPropertyChanged(nameof(HasNoMusics));
        NotifyCurrentChanged();
        CommandManager.InvalidateRequerySuggested();
    }

    private int IndexOfPath(string filePath)
    {
        for (int i = 0; i < Musics.Count; i++)
        {
            if (string.Equals(Musics[i].Music.FilePath, filePath, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private void OpenFoldersDialog()
    {
        FoldersDialogRequested?.Invoke(this, new MusicFoldersViewModel(_folderRepository));
    }

    /// <summary>
    /// Bouton lecture/pause : sans piste en cours, démarre la première de la
    /// liste ; sinon bascule entre pause et reprise.
    /// </summary>
    private void PlayPause()
    {
        if (Musics.Count == 0)
        {
            return;
        }

        if (_currentIndex < 0)
        {
            PlayAtIndex(0);
            return;
        }

        if (_audioPlayer.IsPlaying)
        {
            _audioPlayer.Pause();
        }
        else
        {
            _audioPlayer.Resume();
        }

        OnPropertyChanged(nameof(PlayPauseGlyph));
    }

    private void PlayMusic(MusicItem? music)
    {
        if (music is null)
        {
            return;
        }

        for (int i = 0; i < Musics.Count; i++)
        {
            if (ReferenceEquals(Musics[i].Music, music) || Musics[i].Music.FilePath == music.FilePath)
            {
                PlayAtIndex(i);
                return;
            }
        }
    }

    /// <summary>Piste suivante avec rebouclage ; joue la première si aucune en cours.</summary>
    private void PlayNext()
    {
        PlayAtIndex(PlaylistNavigator.Next(_currentIndex, Musics.Count));
    }

    /// <summary>Piste précédente avec rebouclage ; joue la dernière si aucune en cours.</summary>
    private void PlayPrevious()
    {
        PlayAtIndex(PlaylistNavigator.Previous(_currentIndex, Musics.Count));
    }

    private void PlayAtIndex(int index)
    {
        if (index < 0 || index >= Musics.Count)
        {
            return;
        }

        // Surlignage : seule la ligne de la piste en cours est mise en avant.
        MusicRowViewModel? previousRow = RowAt(_currentIndex);
        if (previousRow is not null)
        {
            previousRow.IsCurrent = false;
        }
        _currentIndex = index;
        MusicRowViewModel currentRow = RowAt(index)!; // index validé juste au-dessus
        currentRow.IsCurrent = true;

        _audioPlayer.Play(Musics[index].Music.FilePath);
        NotifyCurrentChanged();
    }

    private MusicRowViewModel? RowAt(int index) =>
        index >= 0 && index < Musics.Count ? Musics[index] : null;

    /// <summary>Notifie tous les affichages dépendant de la piste en cours.</summary>
    private void NotifyCurrentChanged()
    {
        OnPropertyChanged(nameof(CurrentMusic));
        OnPropertyChanged(nameof(CurrentTrackText));
        OnPropertyChanged(nameof(PlayPauseGlyph));
        UpdateProgress();
    }

    private static MusicItem? ExtractMusic(object? parameter) => parameter switch
    {
        MusicRowViewModel row => row.Music,
        MusicItem music => music,
        _ => null
    };
}
