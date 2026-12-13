using BitRuisseau.Services;
using BitRuisseau.ViewModels;
using BitRuisseau.Views;
using System.Windows;

namespace BitRuisseau {
    /// <summary>
    /// Fenêtre principale (vue) : affiche l'interface et délègue toute la logique
    /// à son MainViewModel. Le code-behind se limite au câblage de la vue.
    /// </summary>
    public partial class MainWindow : Window {
        private readonly MainViewModel _viewModel;

        public MainWindow() {
            InitializeComponent();

            // Composition simple : un service partagé, injecté aux ViewModels.
            _viewModel = new MainViewModel(new MusicLibraryService());
            DataContext = _viewModel;

            // La VM demande l'ouverture du pop-up ; la vue seule sait l'afficher.
            _viewModel.FoldersDialogRequested += OnFoldersDialogRequested;
        }

        private void OnFoldersDialogRequested(object? sender, MusicFoldersViewModel foldersViewModel) {
            var dialog = new MusicFoldersDialog(foldersViewModel) {
                Owner = this
            };
            dialog.ShowDialog();
        }
    }
}
