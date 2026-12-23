using System.Collections.Specialized;
using BitRuisseau.Core;
using BitRuisseau.Core.Network;
using BitRuisseau.ViewModels;
using Xunit;

namespace BitRuisseau.Tests;

public class P2PViewModelTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    [Fact]
    public async Task InitializeSearchAndDownload_UtilisentLeService()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        repository.Add(_temp.FullPath);
        var service = new FakeP2PService();
        var viewModel = new P2PViewModel(service, repository);

        await viewModel.InitializeAsync();
        Assert.Single(viewModel.Peers);
        Assert.Equal(1, viewModel.PeerCount);
        viewModel.Query = "daft";
        await viewModel.SearchAsync();
        P2PMusicResult result = Assert.Single(viewModel.Results);
        viewModel.SelectedResult = result;
        viewModel.DownloadDirectory = _temp.CreateSubDirectory("downloads");
        await viewModel.DownloadAsync();

        Assert.True(service.Started);
        Assert.True(service.CatalogRefreshed);
        Assert.Same(result, service.DownloadedResult);
        Assert.Contains("terminé", viewModel.StatusText);
    }

    [Fact]
    public async Task SelectionPair_ChargeToutesSesMusiques()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService();
        var viewModel = new P2PViewModel(service, repository);
        await viewModel.InitializeAsync();
        viewModel.Query = "ancien filtre";

        viewModel.SelectedPeer = service.Peers[0];

        Assert.Equal(string.Empty, viewModel.Query);
        Assert.Equal("Alice", viewModel.SelectedPeerName);
        Assert.Contains("Alice", viewModel.MusicListHeader);
        Assert.Equal(service.Peers[0].Address, service.LastPeerAddress);
        Assert.Equal(string.Empty, service.LastPeerQuery);
        P2PMusicResult result = Assert.Single(viewModel.Results);
        Assert.Equal("Da Funk", result.Music.Title);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task InitializeChargeLesNomsDesPairsSansNom()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService(hasName: false);
        var viewModel = new P2PViewModel(service, repository);

        await viewModel.InitializeAsync();

        Assert.Equal(string.Empty, service.LastPeerQuery);
        P2PPeer peer = Assert.Single(viewModel.Peers);
        Assert.Equal("Alice", peer.Name);
        Assert.Equal("Alice", peer.DisplayName);
    }

    [Fact]
    public void RefreshPeers_NAffichePasLesPairsSansNom()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService(hasName: false);
        var viewModel = new P2PViewModel(service, repository);

        viewModel.RefreshPeers();

        Assert.Empty(viewModel.Peers);
        Assert.Equal(0, viewModel.PeerCount);
    }

    [Fact]
    public async Task ReloadPeers_ActualiseLaListeEtLesNoms()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService(hasName: false);
        var viewModel = new P2PViewModel(service, repository);
        viewModel.RefreshPeers();
        Assert.Empty(viewModel.Peers);

        await viewModel.ReloadPeersAsync();

        P2PPeer peer = Assert.Single(viewModel.Peers);
        Assert.Equal("Alice", peer.Name);
        Assert.Equal(string.Empty, service.LastPeerQuery);
        Assert.Contains("Rechargement terminé", viewModel.StatusText);
    }

    [Fact]
    public void RefreshPeers_SansChangementNeReinitialisePasLaListe()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService();
        var viewModel = new P2PViewModel(service, repository);
        viewModel.RefreshPeers();
        int resetCount = 0;
        viewModel.Peers.CollectionChanged += (_, args) =>
        {
            if (args.Action == NotifyCollectionChangedAction.Reset)
            {
                resetCount++;
            }
        };

        viewModel.RefreshPeers();

        Assert.Equal(0, resetCount);
    }

    [Fact]
    public async Task SearchAsync_AnnulationPendantRequete_NElevePasException()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService { SearchException = new OperationCanceledException() };
        var viewModel = new P2PViewModel(service, repository);
        await viewModel.InitializeAsync();

        await viewModel.SearchAsync();

        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public async Task CancelOperations_PendantRecherche_NElevePasException()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService { WaitForCancellation = true };
        var viewModel = new P2PViewModel(service, repository);
        await viewModel.InitializeAsync();

        Task search = viewModel.SearchAsync();
        viewModel.CancelOperations();
        await search;

        Assert.True(service.StartToken.IsCancellationRequested);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public void DisplayName_UtiliseLePeerIdSansNom()
    {
        var peer = new P2PPeer("peer-1", "address");

        Assert.Equal("peer-1", peer.DisplayName);
    }

    [Fact]
    public async Task CancelOperations_AnnuleLeTokenDuService()
    {
        var repository = new FolderRepository(Path.Combine(_temp.FullPath, "store"));
        var service = new FakeP2PService();
        var viewModel = new P2PViewModel(service, repository);
        await viewModel.InitializeAsync();

        viewModel.CancelOperations();

        Assert.True(service.StartToken.IsCancellationRequested);
    }

    public void Dispose() => _temp.Dispose();

    private sealed class FakeP2PService : IP2PService
    {
        private static readonly P2PMusicResult Result = new(
            new SharedMusic(new string('a', 64), "Da Funk", "Daft Punk", "Discovery",
                120, "da-funk.mp3", 1024),
            new P2PPeer("peer-1", "/ip4/127.0.0.1/udp/4001/quic-v1/p2p/peer-1")
            {
                Name = "Alice"
            });

        public FakeP2PService(bool hasName = true)
        {
            Peers = hasName
                ? new[] { Result.Peer }
                : new[] { Result.Peer with { Name = string.Empty } };
        }

        public event EventHandler? PeersChanged;
        public IReadOnlyList<P2PPeer> Peers { get; private set; }
        public IReadOnlyList<string> ListenAddresses { get; } = new[] { "listen" };
        public string? LastError => null;
        public bool Started { get; private set; }
        public CancellationToken StartToken { get; private set; }
        public bool CatalogRefreshed { get; private set; }
        public string? LastPeerAddress { get; private set; }
        public string? LastPeerQuery { get; private set; }
        public P2PMusicResult? DownloadedResult { get; private set; }
        public Exception? SearchException { get; init; }
        public bool WaitForCancellation { get; init; }

        public Task StartAsync(CancellationToken cancellationToken = default, bool enableMdns = true)
        {
            Started = true;
            StartToken = cancellationToken;
            return Task.CompletedTask;
        }

        public Task RefreshCatalogAsync(
            IEnumerable<string> folders, CancellationToken cancellationToken = default)
        {
            CatalogRefreshed = true;
            return Task.CompletedTask;
        }

        public async Task<IReadOnlyList<P2PMusicResult>> SearchWithSourceAsync(
            string query, CancellationToken cancellationToken = default)
        {
            if (WaitForCancellation)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            if (SearchException is not null)
            {
                throw SearchException;
            }
            return new[] { Result };
        }

        public Task<IReadOnlyList<P2PMusicResult>> SearchPeerWithSourceAsync(
            string peerAddress, string query, CancellationToken cancellationToken = default)
        {
            LastPeerAddress = peerAddress;
            LastPeerQuery = query;
            Peers = new[] { Result.Peer };
            PeersChanged?.Invoke(this, EventArgs.Empty);
            return Task.FromResult<IReadOnlyList<P2PMusicResult>>(new[] { Result });
        }

        public Task<string> DownloadAsync(
            P2PMusicResult result,
            string destinationDirectory,
            CancellationToken cancellationToken = default)
        {
            DownloadedResult = result;
            return Task.FromResult(Path.Combine(destinationDirectory, result.Music.FileName));
        }

        public ValueTask DisposeAsync() => default;
    }
}
