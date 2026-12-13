using System.Windows;
using BitRuisseau.ViewModels;
using Microsoft.Win32;

namespace BitRuisseau.Views;

/// <summary>
/// Pop-up listant les dossiers de musique répertoriés dans l'application.
/// Aucune logique ici : tout passe par son MusicFoldersViewModel.
/// </summary>
public partial class MusicFoldersDialog : Window
{
    public MusicFoldersDialog(MusicFoldersViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // La VM demande l'ajout ; la vue seule sait ouvrir le gestionnaire de dossiers natif.
        viewModel.AddFolderRequested += (_, _) => PickFolder();
    }

    /// <summary>
    /// Ouvre le gestionnaire de dossiers natif et transmet le dossier choisi
    /// au ViewModel pour qu'il le répertorie.
    /// </summary>
    private void PickFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Sélectionner un dossier de musique"
        };

        if (dialog.ShowDialog(this) == true)
        {
            ((MusicFoldersViewModel)DataContext).AddFolderAt(dialog.FolderName);
        }
    }
}
