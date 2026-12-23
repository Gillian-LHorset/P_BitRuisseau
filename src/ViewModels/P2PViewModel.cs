using System.Collections.Concurrent;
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
    private readonly ConcurrentDictionary<string, byte> _pendingNameRequests = new();
    private CancellationTokenSource? _operationCancellation;
    private int _operationVersion;
    private bool _initialized;
    private bool _isBusy;
    private string _query = string.Empty;
    private string _statusText = "Le service P2P démarrera à l'ouverture.";
    private string _downloadDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "BitRuisseau");
    private P2PMusicResult? _selectedResult;
    private P2PPeer? _selectedPeer;
    private bool _suppressPeerSelection;

    public P2PViewModel(IP2PService p2pService, FolderRepository folderRepository)
    {
        _p2pService = p2pService ?? throw new ArgumentNullException(nameof(p2pService));
        _folderRepository = folderRepository ?? throw new ArgumentNullException(nameof(folderRepository));
        Results = new ObservableCollection<P2PMusicResult>();
        SearchCommand = new RelayCommand(_ => _ = SearchAsync(), _ => !IsBusy);
        ReloadPeersCommand = new RelayCommand(_ => _ = ReloadPeersAsync(), _ => !IsBusy);
        DownloadCommand = new RelayCommand(_ => _ = DownloadAsync(), _ => !IsBusy && SelectedResult is not null);
    }

    public ObservableCollection<P2PMusicResult> Results { get; }
    public ObservableCollection<P2PPeer> Peers { get; } = new();
    public ICommand SearchCommand { get; }
    public ICommand ReloadPeersCommand { get; }
    public ICommand DownloadCommand { get; }
    public bool HasResults => Results.Count > 0;
    public int PeerCount => Peers.Count;
    public bool HasSelectedPeer => SelectedPeer is not null;
    public string SelectedPeerName => SelectedPeer?.DisplayName ?? "Sélectionnez une personne connectée";
    public string MusicListHeader => SelectedPeer is null
        ? "Musiques du pair"
        : $"Musiques de {SelectedPeer.DisplayName}";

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

    public P2PPeer? SelectedPeer
    {
        get => _selectedPeer;
        set
        {
            if (!SetProperty(ref _selectedPeer, value))
            {
                return;
            }

            OnPropertyChanged(nameof(HasSelectedPeer));
            OnPropertyChanged(nameof(SelectedPeerName));
            OnPropertyChanged(nameof(MusicListHeader));
            if (!_suppressPeerSelection)
            {
                if (value is not null)
                {
                    // La sélection affiche tout le catalogue du pair, pas l'ancien filtre.
                    Query = string.Empty;
                }
                _ = LoadPeerMusicsAsync();
            }
        }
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

        BeginOperation(out int operation);
        StatusText = "Démarrage du service P2P…";
        try
        {
            // L'initialisation suit la durée de vie du service, y compris après
            // sa fin normale, afin que CancelOperations reste effectif.
            await _p2pService.StartAsync(_lifetime.Token).ConfigureAwait(true);
            await _p2pService.RefreshCatalogAsync(FolderPaths, _lifetime.Token).ConfigureAwait(true);
            if (!IsCurrentOperation(operation))
            {
                return;
            }

            _initialized = true;
            RefreshPeers();
            StatusText = $"P2P actif — {Peers.Count} pair(s) découvert(s).";
            _ = LoadPeerNamesAsync();
        }
        catch (OperationCanceledException) when (!IsCurrentOperation(operation) || _lifetime.IsCancellationRequested)
        {
            // Une nouvelle opération ou la fermeture de la fenêtre a pris le relais.
        }
        catch (Exception exception)
        {
            if (IsCurrentOperation(operation))
            {
                StatusText = "P2P indisponible : " + exception.Message;
            }
        }
        finally
        {
            EndOperation(operation);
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

    /// <summary>Recharge la liste des pairs et demande leurs noms si nécessaire.</summary>
    public async Task ReloadPeersAsync()
    {
        try
        {
            StatusText = "Rechargement des pairs…";
            RefreshPeers();
            await LoadPeerNamesAsync().ConfigureAwait(true);
            RefreshPeers();
            StatusText = $"Rechargement terminé — {Peers.Count} pair(s) affiché(s).";
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // La fenêtre est en cours de fermeture.
        }
        catch (Exception exception)
        {
            StatusText = "Rechargement impossible : " + exception.Message;
        }
    }

    public void RefreshPeers()
    {
        string? selectedPeerId = SelectedPeer?.PeerId;
        P2PPeer[] peers = _p2pService.Peers
            .Where(peer => !string.IsNullOrWhiteSpace(peer.Name))
            .ToArray();
        _suppressPeerSelection = true;
        try
        {
            // Ne pas vider la collection à chaque annonce mDNS : cela ferait
            // clignoter la liste et pourrait perdre la sélection.
            for (int index = Peers.Count - 1; index >= 0; index--)
            {
                if (!peers.Any(peer => peer.PeerId == Peers[index].PeerId))
                {
                    Peers.RemoveAt(index);
                }
            }

            for (int index = 0; index < peers.Length; index++)
            {
                P2PPeer peer = peers[index];
                int existingIndex = -1;
                for (int candidate = 0; candidate < Peers.Count; candidate++)
                {
                    if (Peers[candidate].PeerId == peer.PeerId)
                    {
                        existingIndex = candidate;
                        break;
                    }
                }

                if (existingIndex < 0)
                {
                    Peers.Insert(index, peer);
                    continue;
                }

                if (existingIndex != index)
                {
                    Peers.Move(existingIndex, index);
                }

                P2PPeer current = Peers[index];
                if (!string.Equals(current.Address, peer.Address, StringComparison.Ordinal) ||
                    !string.Equals(current.Name, peer.Name, StringComparison.Ordinal) ||
                    current.IsReachable != peer.IsReachable)
                {
                    Peers[index] = peer;
                }
            }

            if (selectedPeerId is not null)
            {
                // Conserver la sélection si le pair est toujours présent, sans
                // relancer inutilement le chargement de son catalogue, même si
                // son adresse préférée a changé.
                SelectedPeer = Peers.FirstOrDefault(peer => peer.PeerId == selectedPeerId);
            }
        }
        finally
        {
            _suppressPeerSelection = false;
        }

        OnPropertyChanged(nameof(PeerCount));
        if (selectedPeerId is not null && SelectedPeer is null)
        {
            SetResults(Array.Empty<P2PMusicResult>());
            StatusText = "Le pair sélectionné n'est plus connecté.";
        }
    }

    /// <summary>Demande aux pairs sans nom de répondre avec leur <see cref="P2PPeer.Name"/>.</summary>
    public async Task LoadPeerNamesAsync()
    {
        try
        {
            P2PPeer[] peers = _p2pService.Peers
                .Where(peer => string.IsNullOrWhiteSpace(peer.Name))
                .ToArray();
            if (peers.Length == 0)
            {
                return;
            }

            await Task.WhenAll(peers.Select(LoadPeerNameAsync)).ConfigureAwait(true);
            if (!_lifetime.IsCancellationRequested)
            {
                RefreshPeers();
            }
        }
        catch (Exception)
        {
            // Le chargement des noms est best effort : le pair reste masqué
            // tant qu'aucun nom n'est disponible.
        }
    }

    private async Task LoadPeerNameAsync(P2PPeer peer)
    {
        if (!_pendingNameRequests.TryAdd(peer.PeerId, 0))
        {
            return;
        }

        try
        {
            await _p2pService.SearchPeerWithSourceAsync(
                peer.Address, string.Empty, _lifetime.Token).ConfigureAwait(true);
        }
        catch (Exception)
        {
            // Un pair injoignable ne doit pas empêcher les autres noms d'arriver.
        }
        finally
        {
            _pendingNameRequests.TryRemove(peer.PeerId, out _);
        }
    }

    /// <summary>Charge toutes les musiques du pair sélectionné.</summary>
    public async Task LoadPeerMusicsAsync()
    {
        P2PPeer? peer = SelectedPeer;
        CancellationToken token = BeginOperation(out int operation);
        SetResults(Array.Empty<P2PMusicResult>());

        try
        {
            if (peer is null)
            {
                StatusText = Peers.Count == 0
                    ? "Aucun pair connecté pour le moment."
                    : "Sélectionnez une personne connectée pour voir ses musiques.";
                return;
            }

            StatusText = $"Chargement des musiques de {peer.DisplayName}…";
            IReadOnlyList<P2PMusicResult> results = await _p2pService.SearchPeerWithSourceAsync(
                peer.Address, string.Empty, token).ConfigureAwait(true);
            if (!IsCurrentOperation(operation) ||
                !string.Equals(SelectedPeer?.Address, peer.Address, StringComparison.Ordinal))
            {
                return;
            }

            SetResults(results);
            StatusText = results.Count == 0
                ? $"Aucune musique partagée par {peer.DisplayName}."
                : $"{results.Count} musique(s) de {peer.DisplayName}.";
            if (!string.IsNullOrWhiteSpace(_p2pService.LastError))
            {
                StatusText += " " + _p2pService.LastError;
            }
        }
        catch (OperationCanceledException) when (!IsCurrentOperation(operation) || _lifetime.IsCancellationRequested)
        {
            // Le pair précédent ou la fermeture de la fenêtre a annulé cette requête.
        }
        catch (Exception exception)
        {
            if (IsCurrentOperation(operation))
            {
                StatusText = "Chargement des musiques impossible : " + exception.Message;
            }
        }
        finally
        {
            EndOperation(operation);
        }
    }

    public async Task SearchAsync()
    {
        if (IsBusy)
        {
            return;
        }

        P2PPeer? selectedPeer = SelectedPeer;
        CancellationToken token = BeginOperation(out int operation);
        StatusText = selectedPeer is null
            ? "Recherche auprès des pairs…"
            : $"Recherche dans les musiques de {selectedPeer.DisplayName}…";
        try
        {
            IReadOnlyList<P2PMusicResult> results = selectedPeer is null
                ? await _p2pService.SearchWithSourceAsync(Query, token).ConfigureAwait(true)
                : await _p2pService.SearchPeerWithSourceAsync(selectedPeer.Address, Query, token).ConfigureAwait(true);
            if (!IsCurrentOperation(operation))
            {
                return;
            }

            SetResults(results);
            if (results.Count == 0)
            {
                StatusText = selectedPeer is null
                    ? "Aucun résultat. Vérifiez les pairs découverts."
                    : $"Aucune musique de {selectedPeer.DisplayName} ne correspond à la recherche.";
            }
            else
            {
                StatusText = $"{results.Count} résultat(s).";
            }
            if (!string.IsNullOrWhiteSpace(_p2pService.LastError))
            {
                StatusText += " " + _p2pService.LastError;
            }
        }
        catch (OperationCanceledException) when (!IsCurrentOperation(operation) || _lifetime.IsCancellationRequested)
        {
            // Une nouvelle opération ou la fermeture de la fenêtre a pris le relais.
        }
        catch (Exception exception)
        {
            if (IsCurrentOperation(operation))
            {
                StatusText = "Recherche impossible : " + exception.Message;
            }
        }
        finally
        {
            EndOperation(operation);
        }
    }

    public async Task DownloadAsync()
    {
        if (IsBusy || SelectedResult is not { } result)
        {
            return;
        }

        CancellationToken token = BeginOperation(out int operation);
        StatusText = "Téléchargement en cours…";
        try
        {
            string path = await _p2pService.DownloadAsync(result, DownloadDirectory, token).ConfigureAwait(true);
            if (IsCurrentOperation(operation))
            {
                StatusText = "Téléchargement terminé : " + path;
            }
        }
        catch (OperationCanceledException) when (!IsCurrentOperation(operation) || _lifetime.IsCancellationRequested)
        {
            // Une nouvelle opération ou la fermeture de la fenêtre a pris le relais.
        }
        catch (Exception exception)
        {
            if (IsCurrentOperation(operation))
            {
                StatusText = "Téléchargement impossible : " + exception.Message;
            }
        }
        finally
        {
            EndOperation(operation);
        }
    }

    /// <summary>Annule les opérations réseau en cours et libère le service à la fermeture.</summary>
    public void CancelOperations() => _lifetime.Cancel();

    private IEnumerable<string> FolderPaths => _folderRepository.Folders
        .Select(folder => folder.FullPath)
        .ToArray();

    private CancellationToken BeginOperation(out int operation)
    {
        // Invalider d'abord l'ancienne version évite qu'une annulation synchrone
        // écrive des résultats après le changement de sélection.
        operation = ++_operationVersion;
        _operationCancellation?.Cancel();
        _operationCancellation?.Dispose();
        _operationCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        IsBusy = true;
        return _operationCancellation.Token;
    }

    private bool IsCurrentOperation(int operation) => operation == _operationVersion;

    private void EndOperation(int operation)
    {
        if (!IsCurrentOperation(operation))
        {
            return;
        }

        IsBusy = false;
        _operationCancellation?.Dispose();
        _operationCancellation = null;
    }

    private void SetResults(IEnumerable<P2PMusicResult> results)
    {
        Results.Clear();
        foreach (P2PMusicResult result in results)
        {
            Results.Add(result);
        }
        SelectedResult = null;
        OnPropertyChanged(nameof(HasResults));
    }
}
