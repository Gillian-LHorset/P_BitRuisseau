using BitRuisseau.Core;
using BitRuisseau.Core.Network;
using BitRuisseau.Core.Services;
using BitRuisseau.ViewModels;
using BitRuisseau.Views;
using System.Windows;

namespace BitRuisseau {
    /// <summary>
    /// Fenêtre principale : compose les services et laisse les ViewModels
    /// piloter l'affichage et les commandes.
    /// </summary>
    public partial class MainWindow : Window {
        private readonly FolderRepository _folderRepository;
        private readonly MainViewModel _viewModel;
        private readonly System.Windows.Threading.DispatcherTimer _progressTimer = new() {
            // Rythme de rafraîchissement de la barre de progression.
            Interval = TimeSpan.FromMilliseconds(250)
        };
        private LibraryWatcher? _libraryWatcher;
        private P2PService? _p2pService;
        private P2PViewModel? _p2pViewModel;
        private bool _p2pDialogOpening;
        private bool _closeApproved;
        private bool _closeInProgress;

        public MainWindow() {
            InitializeComponent();

            // Composition simple : un dépôt partagé, injecté aux ViewModels.
            _folderRepository = new FolderRepository();
            _viewModel = new MainViewModel(_folderRepository);
            DataContext = _viewModel;

            // Les VMs demandent l'ouverture des pop-ups ; la vue les affiche.
            _viewModel.FoldersDialogRequested += OnFoldersDialogRequested;
            _viewModel.P2PDialogRequested += OnP2PDialogRequested;

            // La vue seule maîtrise le rythme de l'interface : elle pilote le
            // rafraîchissement de la progression de lecture.
            _progressTimer.Tick += (_, _) => _viewModel.UpdateProgress();
            _progressTimer.Start();

            // Surveillance du disque : une musique supprimée (ou ajoutée) dans
            // l'explorateur fait disparaître (ou apparaître) sa ligne.
            SetupLibraryWatcher();
        }

        /// <summary>
        /// (Re)met en place la surveillance des dossiers répertoriés. Les
        /// événements arrivant sur un thread d'arrière-plan sont re-marshallés
        /// vers le thread de l'interface avant de rafraîchir les catalogues.
        /// </summary>
        private void SetupLibraryWatcher() {
            _libraryWatcher?.Dispose();
            _libraryWatcher = new LibraryWatcher(_viewModel.FolderPaths);
            _libraryWatcher.LibraryChanged += (_, _) => Dispatcher.BeginInvoke(new Action(RefreshLibraries));
        }

        private void RefreshLibraries() {
            _viewModel.RefreshLibrary();
            if (_p2pViewModel is not null) {
                _ = _p2pViewModel.RefreshCatalogAsync();
            }
        }

        private void OnFoldersDialogRequested(object? sender, MusicFoldersViewModel foldersViewModel) {
            var dialog = new MusicFoldersDialog(foldersViewModel) {
                Owner = this
            };
            dialog.ShowDialog();

            // Le pop-up a pu modifier les dossiers répertoriés.
            RefreshLibraries();
            SetupLibraryWatcher();
        }

        private async void OnP2PDialogRequested(object? sender, EventArgs e) {
            if (_p2pDialogOpening || _closeInProgress || _closeApproved) {
                return;
            }
            _p2pDialogOpening = true;
            try {
                await EnsureP2PAsync();
                if (_p2pViewModel is null || _closeInProgress || _closeApproved) {
                    return;
                }

                var dialog = new P2PDialog(_p2pViewModel) {
                    Owner = this
                };
                dialog.ShowDialog();
            }
            catch (Exception exception) {
                if (!_closeInProgress && !_closeApproved) {
                    MessageBox.Show(this, "Impossible de démarrer le réseau P2P : " + exception.Message,
                        "Réseau P2P", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally {
                _p2pDialogOpening = false;
            }
        }

        private async Task EnsureP2PAsync() {
            if (_p2pViewModel is null) {
                var catalog = new MusicCatalog(new MusicLibrary(new TagLibMetadataReader()));
                var service = new P2PService(catalog, name: "Gillian");
                var viewModel = new P2PViewModel(service, _folderRepository);
                _p2pService = service;
                _p2pViewModel = viewModel;
                service.PeersChanged += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
                {
                    viewModel.RefreshPeers();
                    _ = viewModel.LoadPeerNamesAsync();
                }));
            }

            await _p2pViewModel.InitializeAsync();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e) {
            if (_closeApproved || _p2pService is null) {
                _libraryWatcher?.Dispose();
                base.OnClosing(e);
                return;
            }

            e.Cancel = true;
            if (_closeInProgress) {
                return;
            }
            _closeInProgress = true;
            _ = CloseAfterP2PDisposeAsync();
        }

        private async Task CloseAfterP2PDisposeAsync() {
            try {
                _p2pViewModel?.CancelOperations();
                if (_p2pService is not null) {
                    await _p2pService.DisposeAsync();
                }
            }
            catch (Exception exception) {
                System.Diagnostics.Debug.WriteLine(exception);
            }
            finally {
                _libraryWatcher?.Dispose();
                _closeApproved = true;
                Close();
            }
        }
    }
}
