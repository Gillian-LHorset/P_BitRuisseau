using BitRuisseau.Core;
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
        private readonly System.Windows.Threading.DispatcherTimer _progressTimer = new() {
            // Rythme de rafraîchissement de la barre de progression.
            Interval = TimeSpan.FromMilliseconds(250)
        };

        public MainWindow() {
            InitializeComponent();

            // Composition simple : un dépôt partagé, injecté aux ViewModels.
            _viewModel = new MainViewModel(new FolderRepository());
            DataContext = _viewModel;

            // La VM demande l'ouverture du pop-up ; la vue seule sait l'afficher.
            _viewModel.FoldersDialogRequested += OnFoldersDialogRequested;

            // La vue seule maîtrise le rythme de l'interface : elle pilote le
            // rafraîchissement de la progression de lecture.
            _progressTimer.Tick += (_, _) => _viewModel.UpdateProgress();
            _progressTimer.Start();
        }

        private void OnFoldersDialogRequested(object? sender, MusicFoldersViewModel foldersViewModel) {
            var dialog = new MusicFoldersDialog(foldersViewModel) {
                Owner = this
            };
            dialog.ShowDialog();

            // Le pop-up a pu modifier les dossiers répertoriés : la liste de
            // l'accueil est rafraîchie à sa fermeture.
            _viewModel.RefreshLibrary();
        }
    }
}
