using System.Windows.Input;
using BitRuisseau.Commands;
using BitRuisseau.Core;

namespace BitRuisseau.ViewModels;

/// <summary>
/// ViewModel de la fenêtre principale : orchestre les actions du menu
/// « Fichier » et servira de point d'entrée à la navigation entre vues.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly FolderRepository _folderRepository;

    public MainViewModel(FolderRepository folderRepository)
    {
        _folderRepository = folderRepository;
        OpenFoldersDialogCommand = new RelayCommand(_ => OpenFoldersDialog());
    }

    /// <summary>Ouvre le menu « Fichier » et son option d'accès aux dossiers de musique.</summary>
    public ICommand OpenFoldersDialogCommand { get; }

    /// <summary>
    /// Levé quand l'utilisateur demande l'ouverture du pop-up des dossiers.
    /// La vue principale (seule à connaître WPF côté affichage) l'intercepte
    /// pour instancier et afficher la fenêtre correspondante.
    /// </summary>
    public event EventHandler<MusicFoldersViewModel>? FoldersDialogRequested;

    private void OpenFoldersDialog()
    {
        FoldersDialogRequested?.Invoke(this, new MusicFoldersViewModel(_folderRepository));
    }
}
