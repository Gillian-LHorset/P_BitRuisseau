using System.Collections.ObjectModel;
using System.Windows.Input;
using BitRuisseau.Commands;
using BitRuisseau.Core;
using BitRuisseau.Core.Models;

namespace BitRuisseau.ViewModels;

/// <summary>
/// ViewModel du pop-up listant les dossiers de musique répertoriés.
/// La liste vient exclusivement du FolderRepository : chargement, ajout,
/// suppression et persistance.
/// </summary>
public class MusicFoldersViewModel : ViewModelBase
{
    private readonly FolderRepository _repository;

    public MusicFoldersViewModel(FolderRepository repository)
    {
        _repository = repository;

        // Chargement de la liste : purge au passage les dossiers disparus du disque.
        _repository.Load();
        Folders = new ObservableCollection<MusicFolder>(_repository.Folders);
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
    /// Levé quand l'utilisateur demande l'ajout d'un dossier. La vue seule
    /// connaît WPF : elle ouvre le gestionnaire de dossiers natif puis
    /// transmet le dossier choisi à AddFolderAt.
    /// </summary>
    public event EventHandler? AddFolderRequested;

    private void AddFolder()
    {
        AddFolderRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Répertorie le dossier choisi dans le gestionnaire de fichiers natif.</summary>
    public void AddFolderAt(string fullPath)
    {
        if (!_repository.Add(fullPath))
        {
            return;
        }

        Folders.Add(new MusicFolder(fullPath));
    }

    private void RemoveFolder(MusicFolder? folder)
    {
        if (folder is null)
        {
            return;
        }

        if (_repository.Remove(folder))
        {
            Folders.Remove(folder);
        }
    }
}
