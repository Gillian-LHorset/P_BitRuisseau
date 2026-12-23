using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using BitRuisseau.Commands;
using BitRuisseau.Core;
using BitRuisseau.Core.Network;

namespace BitRuisseau.ViewModels;

/// <summary>État et commandes de la fenêtre de partage P2P.</summary>
public sealed class P2PViewModel : ViewModelBase
{
    private readonly IP2PService _p2pService;
    private readonly FolderRepository _folderRepository;
    private readonly CancellationTokenSource _lifetime = new();
    private bool _initialized;
    private bool _isBusy;
    private string _query = string.Empty;
    private string _statusText = "Le service P2P démarrera à l'ouverture.";
    private string _downloadDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "BitRuisseau");
    private P2PMusicResult? _selectedResult;

    public P2PViewModel(IP2PService p2pService, FolderRepository folderRepository)
    {
        _p2pService = p2pService ?? throw new ArgumentNullException(nameof(p2pService));
        _folderRepository = folderRepository ?? throw new ArgumentNullException(nameof(folderRepository));
        Results = new ObservableCollection<P2PMusicResult>();
        SearchCommand = new RelayCommand(_ => _ = SearchAsync(), _ => !IsBusy);
        DownloadCommand = new RelayCommand(_ => _ = DownloadAsync(), _ => !IsBusy && SelectedResult is not null);
    }

    public ObservableCollection<P2PMusicResult> Results { get; }
    public ObservableCollection<P2PPeer> Peers { get; } = new();
    public ICommand SearchCommand { get; }
    public ICommand DownloadCommand { get; }
    public bool HasResults => Results.Count > 0;
    public int PeerCount => Peers.Count;

    public string Query
    {
        get => _query;
        set => SetProperty(ref _query, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string DownloadDirectory
    {
        get => _downloadDirectory;
        set => SetProperty(ref _downloadDirectory, value);
    }

    public P2PMusicResult? SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (SetProperty(ref _selectedResult, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    /// <summary>Démarre le service et indexe les dossiers configurés.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized || IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Démarrage du service P2P…";
        try
        {
            await _p2pService.StartAsync(_lifetime.Token).ConfigureAwait(true);
            await _p2pService.RefreshCatalogAsync(FolderPaths, _lifetime.Token).ConfigureAwait(true);
            _initialized = true;
            RefreshPeers();
            StatusText = $"P2P actif — {Peers.Count} pair(s) découvert(s).";
        }
        catch (Exception exception)
        {
            StatusText = "P2P indisponible : " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Actualise le catalogue après un changement de dossiers.</summary>
    public async Task RefreshCatalogAsync()
    {
        try
        {
            await _p2pService.RefreshCatalogAsync(FolderPaths, _lifetime.Token).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            StatusText = "Catalogue P2P non actualisé : " + exception.Message;
        }
    }

    public void RefreshPeers()
    {
        Peers.Clear();
        foreach (P2PPeer peer in _p2pService.Peers)
        {
            Peers.Add(peer);
        }
        OnPropertyChanged(nameof(PeerCount));
    }

    public async Task SearchAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Recherche auprès des pairs…";
        try
        {
            IReadOnlyList<P2PMusicResult> results = await _p2pService.SearchWithSourceAsync(Query, _lifetime.Token);
            Results.Clear();
            foreach (P2PMusicResult result in results)
            {
                Results.Add(result);
            }
            SelectedResult = null;
            OnPropertyChanged(nameof(HasResults));
            StatusText = results.Count == 0
                ? "Aucun résultat. Vérifiez les pairs découverts."
                : $"{results.Count} résultat(s).";
            if (!string.IsNullOrWhiteSpace(_p2pService.LastError))
            {
                StatusText += " " + _p2pService.LastError;
            }
        }
        catch (Exception exception)
        {
            StatusText = "Recherche impossible : " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DownloadAsync()
    {
        if (IsBusy || SelectedResult is not { } result)
        {
            return;
        }

        IsBusy = true;
        StatusText = "Téléchargement en cours…";
        try
        {
            string path = await _p2pService.DownloadAsync(result, DownloadDirectory, _lifetime.Token);
            StatusText = "Téléchargement terminé : " + path;
        }
        catch (Exception exception)
        {
            StatusText = "Téléchargement impossible : " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Annule la recherche, le téléchargement et l'initialisation en cours.</summary>
    public void CancelOperations() => _lifetime.Cancel();

    private IEnumerable<string> FolderPaths => _folderRepository.Folders
        .Select(folder => folder.FullPath)
        .ToArray();
}
