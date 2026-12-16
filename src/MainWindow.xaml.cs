using BitRuisseau.Core;
using BitRuisseau.Core.Services;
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
        private LibraryWatcher? _libraryWatcher;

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

            // Surveillance du disque : une musique supprimée (ou ajoutée) dans
            // l'explorateur fait disparaître (ou apparaître) sa ligne.
            SetupLibraryWatcher();

            // Libération des watchers système à la fermeture de la fenêtre.
            Closed += (_, _) => _libraryWatcher?.Dispose();
        }

        /// <summary>
        /// (Re)met en place la surveillance des dossiers répertoriés. Les
        /// événements arrivant sur un thread d'arrière-plan sont re-marshallés
        /// vers le thread de l'interface avant de rafraîchir la liste.
        /// </summary>
        private void SetupLibraryWatcher() {
            _libraryWatcher?.Dispose();
            _libraryWatcher = new LibraryWatcher(_viewModel.FolderPaths);
            _libraryWatcher.LibraryChanged += (_, _) => Dispatcher.BeginInvoke(_viewModel.RefreshLibrary);
        }

        private void OnFoldersDialogRequested(object? sender, MusicFoldersViewModel foldersViewModel) {
            var dialog = new MusicFoldersDialog(foldersViewModel) {
                Owner = this
            };
            dialog.ShowDialog();

            // Le pop-up a pu modifier les dossiers répertoriés : la liste de
            // l'accueil est rafraîchie à sa fermeture, et la surveillance du
            // disque est recalée sur la nouvelle liste de dossiers.
            _viewModel.RefreshLibrary();
            SetupLibraryWatcher();
        }
    }
}
