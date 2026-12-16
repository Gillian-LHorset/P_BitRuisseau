using System.Collections.ObjectModel;
using System.Windows.Input;
using BitRuisseau.Commands;
using BitRuisseau.Core;
using BitRuisseau.Core.Models;
using BitRuisseau.Core.Services;

namespace BitRuisseau.ViewModels;

/// <summary>
/// ViewModel de la fenêtre principale : liste les musiques des dossiers
/// configurés sur la page d'accueil et orchestre l'action du menu « Fichier ».
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly FolderRepository _folderRepository;
    private readonly MusicLibrary _musicLibrary;

    public MainViewModel(FolderRepository folderRepository, MusicLibrary? musicLibrary = null)
    {
        _folderRepository = folderRepository;
        _musicLibrary = musicLibrary ?? new MusicLibrary(new TagLibMetadataReader());

        Musics = new ObservableCollection<MusicItem>();
        OpenFoldersDialogCommand = new RelayCommand(_ => OpenFoldersDialog());

        // Chargement initial : dossiers persistés -> scan -> page d'accueil.
        _folderRepository.Load();
        RefreshLibrary();
    }

    /// <summary>Musiques affichées sur la page d'accueil, triées par titre.</summary>
    public ObservableCollection<MusicItem> Musics { get; }

    /// <summary>Vrai tant qu'aucune musique n'est à afficher (état vide de l'accueil).</summary>
    public bool HasNoMusics => Musics.Count == 0;

    /// <summary>Ouvre le menu « Fichier » et son option d'accès aux dossiers de musique.</summary>
    public ICommand OpenFoldersDialogCommand { get; }

    /// <summary>
    /// Levé quand l'utilisateur demande l'ouverture du pop-up des dossiers.
    /// La vue principale (seule à connaître WPF côté affichage) l'intercepte
    /// pour instancier et afficher la fenêtre correspondante.
    /// </summary>
    public event EventHandler<MusicFoldersViewModel>? FoldersDialogRequested;

    /// <summary>
    /// Recharge la liste affichée : dossiers répertoriés -> scan des fichiers
    /// audio -> tri par titre. Appelée au démarrage et à la fermeture du
    /// pop-up des dossiers.
    /// </summary>
    public void RefreshLibrary()
    {
        Musics.Clear();
        foreach (MusicItem music in _musicLibrary.Scan(_folderRepository.Folders.Select(folder => folder.FullPath)))
        {
            Musics.Add(music);
        }

        OnPropertyChanged(nameof(HasNoMusics));
    }

    private void OpenFoldersDialog()
    {
        FoldersDialogRequested?.Invoke(this, new MusicFoldersViewModel(_folderRepository));
    }
}
