using System.Windows;
using BitRuisseau.ViewModels;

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
    }
}
