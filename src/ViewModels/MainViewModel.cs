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
/// et les contrôles de lecture (précédent, lecture/pause, suivant).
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

        Musics = new ObservableCollection<MusicItem>();
        OpenFoldersDialogCommand = new RelayCommand(_ => OpenFoldersDialog());
        PlayPauseCommand = new RelayCommand(_ => PlayPause(), _ => Musics.Count > 0);
        NextCommand = new RelayCommand(_ => PlayNext(), _ => Musics.Count > 0);
        PreviousCommand = new RelayCommand(_ => PlayPrevious(), _ => Musics.Count > 0);
        PlayMusicCommand = new RelayCommand(parameter => PlayMusic(parameter as MusicItem),
                                            parameter => parameter is MusicItem);

        // Fin de piste : on enchaîne automatiquement sur la suivante.
        _audioPlayer.Ended += (_, _) => PlayNext();

        // Chargement initial : dossiers persistés -> scan -> page d'accueil.
        _folderRepository.Load();
        RefreshLibrary();
    }

    /// <summary>Musiques affichées sur la page d'accueil, triées par titre.</summary>
    public ObservableCollection<MusicItem> Musics { get; }

    /// <summary>Vrai tant qu'aucune musique n'est à afficher (état vide de l'accueil).</summary>
    public bool HasNoMusics => Musics.Count == 0;

    /// <summary>Musique en cours de lecture ; null si aucune ou liste vide.</summary>
    public MusicItem? CurrentMusic =>
        _currentIndex >= 0 && _currentIndex < Musics.Count ? Musics[_currentIndex] : null;

    /// <summary>Glyphe du bouton lecture/pause : pause si en lecture, sinon lecture.</summary>
    public string PlayPauseGlyph => _audioPlayer.IsPlaying ? "\uE769" : "\uE768";

    /// <summary>Ouvre le menu « Fichier » et son option d'accès aux dossiers de musique.</summary>
    public ICommand OpenFoldersDialogCommand { get; }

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

    /// <summary>
    /// Recharge la liste affichée : dossiers répertoriés -> scan des fichiers
    /// audio -> tri par titre. Appelée au démarrage et à la fermeture du
    /// pop-up des dossiers. La lecture en cours est arrêtée : la playlist
    /// vient de changer.
    /// </summary>
    public void RefreshLibrary()
    {
        _audioPlayer.Stop();
        _currentIndex = -1;

        Musics.Clear();
        foreach (MusicItem music in _musicLibrary.Scan(_folderRepository.Folders.Select(folder => folder.FullPath)))
        {
            Musics.Add(music);
        }

        OnPropertyChanged(nameof(HasNoMusics));
        OnPropertyChanged(nameof(CurrentMusic));
        OnPropertyChanged(nameof(PlayPauseGlyph));
        CommandManager.InvalidateRequerySuggested();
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
            PlayMusic(Musics[0]);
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

        int index = Musics.IndexOf(music);
        if (index < 0)
        {
            return;
        }

        _currentIndex = index;
        _audioPlayer.Play(music.FilePath);
        OnPropertyChanged(nameof(CurrentMusic));
        OnPropertyChanged(nameof(PlayPauseGlyph));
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

        _currentIndex = index;
        _audioPlayer.Play(Musics[index].FilePath);
        OnPropertyChanged(nameof(CurrentMusic));
        OnPropertyChanged(nameof(PlayPauseGlyph));
    }
}
