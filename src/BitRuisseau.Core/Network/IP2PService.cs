namespace BitRuisseau.Core.Network;

/// <summary>Contrat utilisé par la couche WPF pour piloter le service P2P.</summary>
public interface IP2PService : IAsyncDisposable
{
    event EventHandler? PeersChanged;

    IReadOnlyList<P2PPeer> Peers { get; }
    IReadOnlyList<string> ListenAddresses { get; }
    string? LastError { get; }

    Task StartAsync(CancellationToken cancellationToken = default, bool enableMdns = true);
    Task RefreshCatalogAsync(IEnumerable<string> folders, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<P2PMusicResult>> SearchWithSourceAsync(
        string query, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<P2PMusicResult>> SearchPeerWithSourceAsync(
        string peerAddress, string query, CancellationToken cancellationToken = default);
    Task<string> DownloadAsync(
        P2PMusicResult result,
        string destinationDirectory,
        CancellationToken cancellationToken = default);
}
