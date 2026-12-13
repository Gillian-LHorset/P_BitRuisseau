using System.Collections.ObjectModel;
using System.Windows.Input;
using BitRuisseau.Commands;
using BitRuisseau.Models;
using BitRuisseau.Services;

namespace BitRuisseau.ViewModels;

/// <summary>
/// ViewModel du pop-up listant les dossiers de musique répertoriés.
/// </summary>
public class MusicFoldersViewModel : ViewModelBase
{
    private readonly IMusicLibraryService _library;

    public MusicFoldersViewModel(IMusicLibraryService library)
    {
        _library = library;
        Folders = new ObservableCollection<MusicFolder>(library.Folders);
        Folders.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasFolders));
            OnPropertyChanged(nameof(HasNoFolders));
        };

        AddFolderCommand = new RelayCommand(_ => AddFolder());
        RemoveFolderCommand = new RelayCommand(parameter => RemoveFolder(parameter as MusicFolder),
                                               parameter => parameter is MusicFolder);
    }

    /// <summary>Dossiers répertoriés, affichés dans la liste du pop-up.</summary>
    public ObservableCollection<MusicFolder> Folders { get; }

    /// <summary>Vrai si au moins un dossier est répertorié (bascule des deux états du pop-up).</summary>
    public bool HasFolders => Folders.Count > 0;

    /// <summary>Vrai si aucun dossier n'est répertorié (état vide du pop-up).</summary>
    public bool HasNoFolders => Folders.Count == 0;

    public ICommand AddFolderCommand { get; }

    public ICommand RemoveFolderCommand { get; }

    /// <summary>
    /// Hors périmètre de l'US « Accès à l'ajout de musiques » : la sélection du
    /// dossier et son ajout effectif sont implémentés dans l'US « Ajout de musique ».
    /// La commande et le bouton existent dès maintenant pour la structure du pop-up.
    /// </summary>
    private void AddFolder()
    {
    }

    private void RemoveFolder(MusicFolder? folder)
    {
        if (folder is null)
        {
            return;
        }

        _library.RemoveFolder(folder);
        Folders.Remove(folder);
    }
}
